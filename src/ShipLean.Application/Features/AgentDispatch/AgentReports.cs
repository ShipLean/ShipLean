using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Comments;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.IssueIntake;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Webhooks;

namespace ShipLean.Application.Features.AgentDispatch;

// IAgentReports: what an agent writes back (Half 2 of the dispatch protocol). Each write runs in one transaction that holds the
// session row's lock (SELECT ... FOR UPDATE), the same lock AgentPrompter takes, so two reports (or a report and a Stop) on one
// session never interleave. Every query names the connection, so another connection's session is simply not found.
//
// State follows the last activity (provider doc, Half 2): thought and action are working, an elicitation is input required, a
// response is completed (canceled when Stop was requested, which is how an agent answers Stop) and an error is failed. A session
// that has ended refuses further activities and updates (validation: "has ended"); a stale one moves again unless the item has since
// started another session (and if a start wins the race for the live slot, the activity is kept and the session stays stale). An ephemeral activity (thought and action only) is marked replaced (replaced_at, which every read leaves out) when the session's next activity arrives.
// The body of a response or error is also posted as a comment, written as the user who started the session and stamped with the
// connection name, so it never becomes a `prompted` webhook. The session changed event goes out after each commit.
// A session an automation started (it has a run) differs for its response: a completed one saves what the closing block says on the
// run, in the same transaction; the comment leaves the block out; and the comment is posted before the notification, which finishes
// the run and may start the next agent.
// A propose session's response (D9, C4) also enqueues a `proposal` issue_job (key proposal:<sessionId>, payload { sessionId, body }) in the
// activity's own transaction, so the response and the job that processes it commit together or not at all. When the item has no
// GitHub issue, the response still commits but the session ends failed, with no job (a warning names the session).
public sealed class AgentReports(
    NpgsqlDataSource dataSource,
    ICommentStore comments,
    IPullRequestLinks pullRequestLinks,
    AgentSessionNotifier notifier,
    IDesignAgentResults designResults,
    IGitHubIssueStore githubIssues,
    IIssueJobs issueJobs,
    IProjectEvents events,
    TimeProvider time,
    ILogger<AgentReports> logger) : IAgentReports
{
    private const string Thought = "thought";
    private const string Action = "action";
    private const string Elicitation = "elicitation";
    private const string Response = "response";
    private const string Error = "error";

    // Linear sends nothing near these; they bound what a connection can make the database hold.
    public const int MaxActivityText = 64 * 1024;
    public const int MaxPlanSteps = 100;
    public const int MaxExternalUrls = 50;

    private static readonly string[] Types = [Thought, Action, Elicitation, Response, Error];
    private static readonly string[] PlanStatuses = ["pending", "inProgress", "completed", "canceled"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Guid> CreateActivityAsync(AgentReporter reporter, AgentActivityCreate create, CancellationToken cancellationToken = default)
    {
        Validate(create);
        var now = time.GetUtcNow();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var session = await LockAsync(connection, transaction, reporter, create.SessionId, cancellationToken);

        var id = create.Id ?? Guid.CreateVersion7();
        if (create.Id is not null)
        {
            var owner = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT session_id FROM agent_activity WHERE id = @id", new { id }, transaction, cancellationToken: cancellationToken));
            if (owner == create.SessionId)
            {
                return id;
            }
            if (owner is not null)
            {
                throw ApiException.Validation("That activity id is already used.", "id");
            }
        }

        RequireNotEnded(session);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE agent_activity SET replaced_at = @now WHERE session_id = @sessionId AND ephemeral AND replaced_at IS NULL", new { sessionId = create.SessionId, now }, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO agent_activity (id, session_id, type, body, action, parameter, result, ephemeral, signal, created_at)
            VALUES (@id, @sessionId, @type, @body, @action, @parameter, @result, @ephemeral, @signal, @now)
            """,
            new { id, sessionId = create.SessionId, type = create.Type, body = create.Body, action = create.Action, parameter = create.Parameter, result = create.Result, ephemeral = create.Ephemeral, signal = create.Signal, now },
            transaction, cancellationToken: cancellationToken));
        var ended = await MoveStateAsync(connection, transaction, session, create, now, cancellationToken);
        if (create.Type == Response && session.Mode == AgentSessionModes.Propose && session.WorkItemId is { } proposalItem && !await EnqueueProposalAsync(transaction, proposalItem, create, cancellationToken))
        {
            ended = await FailAsync(connection, transaction, create.SessionId, now, cancellationToken);
        }

        var run = await connection.QuerySingleOrDefaultAsync<SessionRun>(new CommandDefinition(
            "SELECT project_id AS projectId, work_item_id AS workItemId, ended_at IS NULL AS open FROM automation_run WHERE session_id = @sessionId",
            new { sessionId = create.SessionId }, transaction, cancellationToken: cancellationToken));
        var closing = run is not null && create.Type == Response ? ClosingState.Parse(create.Body) : null;
        var finishing = closing is not null && ended == AgentSessionStates.Completed;
        if (finishing)
        {
            await AutomationRunWrites.MarkSettlingAsync(transaction, create.SessionId, closing!, now);
        }

        await transaction.CommitAsync(cancellationToken);
        if (run is null)
        {
            await notifier.ChangedAsync(create.SessionId, ended);
        }
        else if (finishing && run.Open)
        {
            await events.PublishAsync(new StateLockChanged(run.ProjectId, run.WorkItemId, true));
        }

        if (session.Mode == AgentSessionModes.Design)
        {
            // A design session's output is the design's, never the Feature's: it settles the design's batch and posts no comment.
            if (create.Type is Elicitation or Response or Error)
            {
                await designResults.ActivityAsync(create.SessionId, create.Type, create.Body!, cancellationToken);
            }
        }
        else if (create.Type is Response or Error && session.WorkItemId is { } itemId) // a ritual's session has no item to comment on: its log is the output
        {
            var body = closing is null or { Kind: ClosingStateKind.None } ? create.Body! : closing.Body;
            if (body.Length > 0) // an answer that was only the block says nothing to people
            {
                // With a run the notification still has to follow, so a caller that has gone away cancels nothing here.
                await PostCommentAsync(reporter, session, itemId, body, run is null ? cancellationToken : CancellationToken.None);
            }
        }

        if (run is not null)
        {
            await notifier.ChangedAsync(create.SessionId, ended);
        }

        return id;
    }

    public async Task UpdateSessionAsync(AgentReporter reporter, Guid sessionId, AgentSessionChange change, CancellationToken cancellationToken = default)
    {
        ValidateChange(change);
        var now = time.GetUtcNow();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var session = await LockAsync(connection, transaction, reporter, sessionId, cancellationToken);
        RequireNotEnded(session);

        var before = Parse(session.ExternalUrls);
        var urls = (change.ExternalUrls ?? before).ToList();
        foreach (var added in change.Added ?? [])
        {
            var at = urls.FindIndex(u => u.Url == added.Url);
            if (at >= 0)
            {
                urls[at] = added;
            }
            else
            {
                urls.Add(added);
            }
        }
        urls.RemoveAll(u => change.Removed?.Contains(u.Url) == true);
        if (urls.Count > MaxExternalUrls)
        {
            throw ApiException.Validation($"A session can have at most {MaxExternalUrls} external URLs.", "externalUrls");
        }
        var plan = change.Plan is null ? session.Plan : JsonSerializer.Serialize(change.Plan.Select(p => new { content = p.Content, status = p.Status }), Json);

        await connection.ExecuteAsync(new CommandDefinition(
            $"""
            UPDATE agent_session
            SET external_urls = @urls::jsonb, plan = @plan::jsonb,
                last_activity_at = CASE WHEN state IN {AgentSessionStates.TerminalSql} THEN last_activity_at ELSE @now END
            WHERE id = @id
            """,
            new { id = sessionId, urls = JsonSerializer.Serialize(urls.Select(u => new { url = u.Url, label = u.Label }), Json), plan, now },
            transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        await notifier.ChangedAsync(sessionId);

        var known = before.Select(u => u.Url).ToHashSet();
        foreach (var url in urls.Where(u => !known.Contains(u.Url)))
        {
            await LinkPullRequestAsync(reporter, session.WorkItemId, url, cancellationToken);
        }
    }

    public async Task<AgentComment> CreateCommentAsync(AgentReporter reporter, string issue, string body, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var session = await connection.QuerySingleOrDefaultAsync<SessionOnItem>(new CommandDefinition(
            $"""
            SELECT s.work_item_id AS workItemId, s.created_by AS createdBy
            FROM agent_session s JOIN work_item w ON w.id = s.work_item_id
            WHERE s.connection_id = @connectionId AND (w.id = @id OR w.key = @key) AND s.mode <> 'design'
              AND (s.state NOT IN {AgentSessionStates.TerminalSql} OR coalesce(s.ended_at, s.last_activity_at) >= @since)
            ORDER BY s.created_at DESC LIMIT 1
            """,
            new { since = time.GetUtcNow() - AgentSessionAccess.EndedWindow, connectionId = reporter.ConnectionId, id = Guid.TryParse(issue, out var parsed) ? parsed : Guid.Empty, key = issue.Trim().ToUpperInvariant() },
            cancellationToken: cancellationToken)) ?? throw ApiException.NotFound("Issue not found.");
        var added = await comments.AddAsAgentAsync(session.WorkItemId, new CommentCreate(body), reporter.Name, session.CreatedBy, cancellationToken);
        return new AgentComment(added.Id, added.WorkItemId, added.Body, added.CreatedAt);
    }

    private static async Task<LockedSession> LockAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, AgentReporter reporter, Guid sessionId, CancellationToken cancellationToken)
        => await connection.QuerySingleOrDefaultAsync<LockedSession>(new CommandDefinition(
            """
            SELECT work_item_id AS workItemId, state, stop_requested_at AS stopRequestedAt, created_by AS createdBy,
                   external_urls::text AS externalUrls, plan::text AS plan, mode
            FROM agent_session WHERE id = @sessionId AND connection_id = @connectionId FOR UPDATE
            """,
            new { sessionId, connectionId = reporter.ConnectionId }, transaction, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("Agent session not found.");

    private static async Task<string?> MoveStateAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, LockedSession session, AgentActivityCreate create, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (AgentSessionStates.IsTerminal(session.State))
        {
            return null;
        }

        var next = create.Type switch
        {
            Elicitation => AgentSessionStates.InputRequired,
            Response => session.StopRequestedAt is null ? AgentSessionStates.Completed : AgentSessionStates.Canceled,
            Error => AgentSessionStates.Failed,
            _ => AgentSessionStates.Working,
        };
        var ended = AgentSessionStates.IsTerminal(next) ? now : (DateTimeOffset?)null;
        // Why it ended (C2), in the same UPDATE as the state; a live state (which revives a stale session) clears both columns.
        (string? Reason, string? Detail) end = next switch
        {
            AgentSessionStates.Completed => (AgentEndReasons.Completed, null),
            AgentSessionStates.Canceled => (AgentEndReasons.Canceled, null),
            AgentSessionStates.Failed => (AgentEndReasons.AgentError, AgentEndDetail.AgentError(create.Body)),
            _ => (null, null),
        };
        // A stale session whose item has started another one stays stale (the unique index allows one live session), but still records the activity time.
        // A concurrent start can still take the live slot between that check and this update (the unique index refuses the revival):
        // the activity is kept and the session stays stale. A savepoint keeps the refusal from poisoning the transaction.
        var moved = 0;
        await transaction.SaveAsync("move", cancellationToken);
        try
        {
            moved = await connection.ExecuteAsync(new CommandDefinition(
                $"""
                UPDATE agent_session SET state = @next, last_activity_at = @now, ended_at = @ended, end_reason = @reason, end_detail = @detail, end_hook_at = NULL
                WHERE id = @id
                  AND (state <> 'stale' OR @next NOT IN ('working', 'inputRequired')
                       OR NOT EXISTS (SELECT 1 FROM agent_session o WHERE o.work_item_id IS NOT DISTINCT FROM (SELECT work_item_id FROM agent_session WHERE id = @id) AND o.ritual_id IS NOT DISTINCT FROM (SELECT ritual_id FROM agent_session WHERE id = @id) AND o.id <> @id AND o.design_name IS NOT DISTINCT FROM (SELECT design_name FROM agent_session WHERE id = @id) AND o.state IN {AgentSessionStates.LiveSql}))
                """,
                new { id = create.SessionId, next, now, ended, reason = end.Reason, detail = end.Detail }, transaction, cancellationToken: cancellationToken));
        }
        catch (PostgresException refused) when (refused.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await transaction.RollbackAsync("move", cancellationToken);
        }

        if (moved == 0)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE agent_session SET last_activity_at = @now WHERE id = @id", new { id = create.SessionId, now }, transaction, cancellationToken: cancellationToken));
        }

        return moved > 0 && ended is not null ? next : null;
    }

    // False when the session's item has no GitHub issue. The starter refuses that, so it means the issue was repointed or the session
    // was started some other way: the response is kept, no job is made, and the caller fails the session, so the relay stops retrying.
    private async Task<bool> EnqueueProposalAsync(NpgsqlTransaction transaction, Guid workItemId, AgentActivityCreate create, CancellationToken cancellationToken)
    {
        var issue = await githubIssues.FindByWorkItemAsync(workItemId, transaction, cancellationToken);
        if (issue is null)
        {
            logger.LogWarning("Propose session {SessionId} answered on item {WorkItemId}, which has no GitHub issue; the session is failed and no proposal job is made", create.SessionId, workItemId);
            return false;
        }

        var payload = JsonSerializer.Serialize(new { sessionId = create.SessionId, body = create.Body }, Json);
        await issueJobs.EnqueueAsync(IssueJobKind.Proposal, $"proposal:{create.SessionId}", issue.Id, issue.ProjectId, payload, transaction, cancellationToken);
        return true;
    }

    // Ends the session as failed (terminal, so its item can start another) with end reason proposalWithoutIssue, overwriting the
    // completed that MoveStateAsync wrote for the response; returns the new state for the changed event. Its one caller is a propose
    // session whose item has no GitHub issue.
    private static async Task<string> FailAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid sessionId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE agent_session
            SET state = @failed, ended_at = coalesce(ended_at, @now), last_activity_at = @now, end_reason = @reason, end_detail = @detail
            WHERE id = @sessionId
            """,
            new { sessionId, failed = AgentSessionStates.Failed, now, reason = AgentEndReasons.ProposalWithoutIssue, detail = AgentEndDetail.ProposalWithoutIssue }, transaction, cancellationToken: cancellationToken));
        return AgentSessionStates.Failed;
    }

    // An ended session takes no more activities or updates; the relay posts its final response while the session is still live.
    private static void RequireNotEnded(LockedSession session)
    {
        if (AgentSessionStates.IsTerminal(session.State))
        {
            throw ApiException.Validation("This agent session has ended.", "agentSessionId");
        }
    }

    // The activity is committed already, so a comment that cannot be written (a body over the limit) is logged, not thrown back
    // at an agent whose report did land.
    private async Task PostCommentAsync(AgentReporter reporter, LockedSession session, Guid workItemId, string body, CancellationToken cancellationToken)
    {
        try
        {
            await comments.AddAsAgentAsync(workItemId, new CommentCreate(body), reporter.Name, session.CreatedBy, cancellationToken);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogWarning(failed, "Could not post an agent's response as a comment on item {WorkItemId}", workItemId);
        }
    }

    // A ritual's session has no item: the link stays on the session's external URLs and nothing is linked.
    private async Task LinkPullRequestAsync(AgentReporter reporter, Guid? workItemId, AgentExternalUrl url, CancellationToken cancellationToken)
    {
        if (workItemId is not { } itemId)
        {
            return;
        }

        try
        {
            await pullRequestLinks.LinkAsync(itemId, url.Url, url.Label, $"agent {reporter.Name}", cancellationToken);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Could not link {Url} to item {WorkItemId}", url.Url, itemId);
        }
    }

    private static void Validate(AgentActivityCreate create)
    {
        if (create.Type == "prompt")
        {
            throw ApiException.Validation("An agent cannot create a prompt activity; only people prompt.", "content");
        }
        if (!Types.Contains(create.Type))
        {
            throw ApiException.Validation($"Activity type must be one of {string.Join(", ", Types)}.", "content");
        }
        if (create.Ephemeral && create.Type is not (Thought or Action))
        {
            throw ApiException.Validation("Only a thought or an action can be ephemeral.", "ephemeral");
        }
        if (new[] { create.Body, create.Action, create.Parameter, create.Result }.Any(t => t?.Length > MaxActivityText))
        {
            throw ApiException.Validation($"An activity's text can be at most {MaxActivityText:N0} characters.", "content");
        }
        if (create.Type == Action ? string.IsNullOrWhiteSpace(create.Action) : string.IsNullOrWhiteSpace(create.Body))
        {
            throw ApiException.Validation(create.Type == Action ? "An action needs an action." : $"A {create.Type} needs a body.", "content");
        }
    }

    private static void ValidateChange(AgentSessionChange change)
    {
        var bad = (change.ExternalUrls ?? []).Concat(change.Added ?? []).FirstOrDefault(u => !IsWebUrl(u.Url));
        if (bad is not null)
        {
            throw ApiException.Validation($"'{bad.Url}' is not an http or https URL.", "externalUrls");
        }
        if ((change.Plan ?? []).Count > MaxPlanSteps)
        {
            throw ApiException.Validation($"A plan can have at most {MaxPlanSteps} steps.", "plan");
        }
        if ((change.ExternalUrls ?? []).Count > MaxExternalUrls || (change.Added ?? []).Count > MaxExternalUrls)
        {
            throw ApiException.Validation($"A session can have at most {MaxExternalUrls} external URLs.", "externalUrls");
        }
        if ((change.Plan ?? []).Any(s => string.IsNullOrWhiteSpace(s.Content) || !PlanStatuses.Contains(s.Status)))
        {
            throw ApiException.Validation($"A plan step needs content and a status of {string.Join(", ", PlanStatuses)}.", "plan");
        }
    }

    private static bool IsWebUrl(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    private static List<AgentExternalUrl> Parse(string json)
        => [.. (JsonSerializer.Deserialize<List<StoredUrl>>(json, Json) ?? []).Select(u => new AgentExternalUrl(u.Label ?? string.Empty, u.Url))];

    private sealed record StoredUrl(string Url, string? Label);

    private sealed record LockedSession(Guid? WorkItemId, string State, DateTimeOffset? StopRequestedAt, Guid CreatedBy, string ExternalUrls, string Plan, string Mode);

    private sealed record SessionRun(Guid ProjectId, Guid WorkItemId, bool Open);

    private sealed record SessionOnItem(Guid WorkItemId, Guid CreatedBy);
}
