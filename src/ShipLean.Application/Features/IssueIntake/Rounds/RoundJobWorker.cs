using System.Data.Common;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.IssueIntake;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.IssueIntake.Rounds;

// Runs one `round` job at a time (D18): starts the issue's propose session as the project's run-as member (D8), with the round
// prompt and the closest items. Resumable: a propose session on the item created since the job was enqueued means an earlier
// claim got as far as the start, so the job only completes and nothing starts twice. The start itself is fenced: its transaction
// claims round-session:<jobKey> with the new session id, so a worker that lost its lease while paused, and overlaps a later
// claim of the same job, starts nothing (the claim also makes the new session the issue's proposal_session_id); it then completes the job with its own lease token, which a stale lease can't
// (the job stays with its current holder). A starter block (no connection, no
// repository, a live session) holds the issue and completes the job in one transaction. A project that no
// longer takes the repository completes the job with nothing done. An issue closed on GitHub since the job was enqueued starts
// no session (D13: a round ends in a post): the issue is held the same way, so once it is reopened an author's reply or a
// maintainer's /shiplean can ask for a round again (left proposing, it would wait for a proposal that never comes). Anything
// thrown fails the job, which retries with backoff.
public sealed class RoundJobWorker(
    IIssueJobs jobs,
    IGitHubIssueStore issues,
    RoundHolds holds,
    ClosestItems closest,
    IAgentSessionStarter starter,
    IIssueEffects effects,
    IServiceScopeFactory scopes,
    NpgsqlDataSource dataSource,
    IProjectEvents events,
    ILogger<RoundJobWorker> logger)
{
    public const string ClosedExplanation =
        "Held for a maintainer: the issue was closed on GitHub before its proposal session started, so none was started. Once it is reopened, a maintainer can comment /shiplean on the GitHub issue to continue.";

    // False when no round job was due.
    public async Task<bool> RunNextAsync(CancellationToken cancellationToken)
    {
        var job = await jobs.ClaimNextAsync(IssueJobKind.Round, cancellationToken);
        if (job is null)
        {
            return false;
        }

        try
        {
            await RunAsync(job, cancellationToken);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Round job {JobId} for github_issue {IssueId} failed", job.Id, job.GitHubIssueId);
            await jobs.FailAsync(job.Id, job.LeaseToken, failed.Message, null, CancellationToken.None);
        }

        return true;
    }

    private async Task RunAsync(IssueJob job, CancellationToken cancellationToken)
    {
        var issue = await issues.FindByIdAsync(job.GitHubIssueId, null, cancellationToken)
            ?? throw new InvalidOperationException($"No github_issue {job.GitHubIssueId}.");
        if (await StartedSinceAsync(issue.WorkItemId, job.CreatedAt, cancellationToken))
        {
            await jobs.CompleteAsync(job.Id, job.LeaseToken, null, cancellationToken);
            return;
        }

        var project = await TakingProject.FindAsync(scopes, issue, cancellationToken);
        if (project is null)
        {
            logger.LogInformation("Round job {JobId}: {Issue} is no longer taken by its project", job.Id, issue.Issue);
            await jobs.CompleteAsync(job.Id, job.LeaseToken, null, cancellationToken);
            return;
        }

        var runAs = project.RunAsUserId ?? throw new InvalidOperationException($"Project {project.ProjectKey} takes issues with no run-as member.");
        if (!issue.OpenOnGitHub)
        {
            await HoldAsync(job, IssueProposalSessions.IssueClosed, ClosedExplanation, runAs, cancellationToken);
            return;
        }

        var round = JsonSerializer.Deserialize<RoundJobPayload>(job.Payload)?.Round
            ?? throw new InvalidOperationException($"Round job {job.Id} has no round.");
        var related = await closest.FindAsync(issue, runAs, cancellationToken);
        var instructions = await ResolveInstructionsAsync(project, issue, runAs, cancellationToken);
        var prompt = RoundPrompt.Build(instructions, round, related);
        var outcome = await starter.StartWinnerAsync(
            issue.WorkItemId, runAs, null, (_, _) => Task.FromResult(prompt), cancellationToken, AgentSessionMode.Propose, related,
            (transaction, token) => ClaimSessionAsync(job, issue, transaction, token));
        if (outcome.Block is { } block)
        {
            await HoldAsync(
                job,
                JsonNamingPolicy.CamelCase.ConvertName(block.ToString()),
                $"Held for a maintainer: the proposal session could not start. {AgentStartMessages.For(block)} {IssueProposalSessions.Continue}",
                runAs,
                cancellationToken);
            return;
        }

        await jobs.CompleteAsync(job.Id, job.LeaseToken, null, cancellationToken);
    }

    // The Issue proposal in use for the project (D7), served as "other": a proposal session has no OAuth client (D16). Off a request, so
    // the run-as member rides on the request (C3). It has no MCP tools either, so the prompt holds its files' text.
    private async Task<string> ResolveInstructionsAsync(IssueIntakeProject project, GitHubIssueRecord issue, Guid runAs, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var itemKey = await connection.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT key FROM work_item WHERE id = @WorkItemId", new { issue.WorkItemId }, cancellationToken: cancellationToken));
        await using var scope = scopes.CreateAsyncScope();
        var resolved = await scope.ServiceProvider.GetRequiredService<IPromptResolver>().ResolveAsync(
            new PromptRequest(project.ProjectId, PromptKey.IssueProposal, PromptAgents.Other, itemKey, runAs, InlineFiles: true), cancellationToken);
        return resolved.WithFiles(resolved.Text);
    }

    // Inside the start's transaction, after the session insert: the new session is the item's only live one.
    private async Task<bool> ClaimSessionAsync(IssueJob job, GitHubIssueRecord issue, DbTransaction transaction, CancellationToken cancellationToken)
    {
        var sessionId = await transaction.Connection!.QuerySingleAsync<Guid>(new CommandDefinition(
            $"SELECT id FROM agent_session WHERE work_item_id = @WorkItemId AND mode <> 'design' AND state IN {AgentSessionLiveStates.Sql}",
            new { issue.WorkItemId },
            transaction,
            cancellationToken: cancellationToken));
        if (!await effects.TryClaimAsync(IssueProposalSessions.SessionKey(job.Key), issue.Id, sessionId, transaction, cancellationToken))
        {
            return false;
        }

        // The issue's active session (X2): the proposal worker moves the phase only for this session, so a late response of an
        // older round can't post over this one.
        await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            "UPDATE github_issue SET proposal_session_id = @sessionId, updated_at = now() WHERE id = @Id",
            new { sessionId, issue.Id },
            transaction,
            cancellationToken: cancellationToken));
        return true;
    }

    private async Task<bool> StartedSinceAsync(Guid workItemId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM agent_session WHERE work_item_id = @workItemId AND mode = 'propose' AND created_at >= @since)",
            new { workItemId, since = since.ToUniversalTime() },
            cancellationToken: cancellationToken));
    }

    // The hold and the job's completion commit together; a stale lease (another worker has the job now) drops both. The item's
    // hold comment is published after the commit.
    private async Task HoldAsync(IssueJob job, string reason, string explanation, Guid runAs, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var issue = await issues.FindByIdAsync(job.GitHubIssueId, transaction, cancellationToken)
            ?? throw new InvalidOperationException($"No github_issue {job.GitHubIssueId}.");
        var noted = await holds.HoldAsync(issue, reason, explanation, runAs, transaction, cancellationToken);
        if (!await jobs.CompleteAsync(job.Id, job.LeaseToken, transaction, cancellationToken))
        {
            return;
        }

        await transaction.CommitAsync(cancellationToken);
        if (noted)
        {
            await events.PublishAsync(new CommentsChanged(issue.ProjectId, issue.WorkItemId));
        }
    }
}
