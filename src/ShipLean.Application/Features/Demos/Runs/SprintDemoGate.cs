using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Demos.Runs;

// The demo of a sprint waits for that sprint's retro analysis. Whoever starts a demo early holds it with HoldAsync; the analysis writer releases it.
// Release never injects the automatic run or the button's runs: both use this gate.
public sealed class SprintDemoGate(
    NpgsqlDataSource dataSource,
    IDemoRunStarter starter,
    IAgentSessionStarter sessions,
    IProjectEvents events,
    ILogger<SprintDemoGate> logger) : ISprintDemoGate
{
    public const string WaitingMessage = "Waiting for this sprint's retro analysis. Ask an agent to run it; the demo starts by itself when the analysis is saved.";
    public const string RequesterLeftMessage = "The person who asked for this demo is no longer in the project. Press Create demo to ask again.";

    // An analysis of the sprint s, saved since it was closed.
    private const string HasAnalysis =
        """
        EXISTS (
            SELECT 1 FROM retro_analysis a
            WHERE a.sprint_id = s.id AND a.scope_kind = 'sprint' AND a.archived_at IS NULL AND (s.closed_at IS NULL OR a.created_at >= s.closed_at))
        """;

    private const string Ready = "SELECT EXISTS (SELECT 1 FROM sprint s WHERE s.id = @sprintId AND " + HasAnalysis + ")";

    // A button's hold records its request in the same write; the automatic run has recorded its own already. Returns whether the demo waited before.
    private const string Hold =
        """
        UPDATE sprint s SET demo_waits_for_analysis = true, demo_blocked_message = @message,
            demo_requested_by = COALESCE(@buttonUserId::uuid, s.demo_requested_by),
            demo_requested_via = CASE WHEN @buttonUserId::uuid IS NULL THEN s.demo_requested_via ELSE 'button' END,
            demo_requested_at = CASE WHEN @buttonUserId::uuid IS NULL THEN s.demo_requested_at ELSE @now END
        FROM (SELECT id, demo_waits_for_analysis AS waited FROM sprint WHERE id = @sprintId FOR UPDATE) before
        WHERE s.id = before.id
        RETURNING before.waited
        """;

    // Ready is part of the claim: a release for an analysis from before the close leaves the demo waiting.
    private const string Claim =
        """
        UPDATE sprint s SET demo_waits_for_analysis = false, demo_blocked_message = NULL
        WHERE s.id = @sprintId AND s.project_id = @projectId AND s.archived_at IS NULL AND s.demo_waits_for_analysis AND
        """ + " " + HasAnalysis + " RETURNING s.name, s.demo_requested_by AS userId, s.demo_requested_via AS via";

    private const string Member = "SELECT EXISTS (SELECT 1 FROM project_member WHERE project_id = @projectId AND user_id = @userId AND archived_at IS NULL)";

    // A refusal is not stored over a demo that another start is already making.
    private const string Refuse =
        """
        UPDATE sprint s SET demo_blocked_message = @message
        WHERE s.id = @sprintId AND NOT EXISTS (
            SELECT 1 FROM agent_session a WHERE a.work_item_id = s.demo_work_item_id AND a.mode <> 'design' AND a.state IN
        """ + " " + AgentSessionLiveStates.Sql + ")";

    public async Task<bool> IsReadyAsync(Guid sprintId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(Ready, new { sprintId }, cancellationToken: cancellationToken));
    }

    public async Task ReleaseAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken)
    {
        try
        {
            Claimed? claimed;
            await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
            {
                claimed = await connection.QuerySingleOrDefaultAsync<Claimed>(new CommandDefinition(Claim, new { sprintId, projectId }, cancellationToken: cancellationToken));
            }

            if (claimed is not null)
            {
                await StartAsync(projectId, sprintId, claimed, cancellationToken);
            }
        }
        catch (Exception failed)
        {
            logger.LogError(failed, "Releasing the demo of sprint {SprintId} failed", sprintId);
        }
    }

    // Holds the demo until the analysis is saved. The flag is set before the second check, so an analysis saved in between is not missed:
    // its writer finds the flag, or this does, and only one of them wins the claim.
    public static async Task HoldAsync(
        NpgsqlDataSource dataSource, ISprintDemoGate gate, IProjectEvents events, IUsageEvents usage, TimeProvider time, Held held, CancellationToken cancellationToken)
    {
        bool waited;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            waited = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                Hold, new { message = WaitingMessage, buttonUserId = held.ButtonUserId, now = time.GetUtcNow(), sprintId = held.SprintId }, cancellationToken: cancellationToken));
        }

        if (!waited)
        {
            usage.Track(new UsageEvent(
                UsageEventNames.SprintDemoHeldForAnalysis, UsageSurface.System, UsageActor.System, held.ProjectId, 1, UsageOutcome.Ok,
                null, null, $"system:{nameof(SprintDemoGate)}", time.GetUtcNow(), new Dictionary<string, object>()));
        }

        await events.PublishAsync(new SprintDemoChanged(held.ProjectId, held.SprintId));
        // The flag is committed: an aborted request must not leave a demo that nothing releases.
        if (await gate.IsReadyAsync(held.SprintId, CancellationToken.None))
        {
            await gate.ReleaseAsync(held.ProjectId, held.SprintId, CancellationToken.None);
        }
    }

    // The claim is won: start as the person who asked, with the automatic run's checks and messages.
    private async Task StartAsync(Guid projectId, Guid sprintId, Claimed claimed, CancellationToken cancellationToken)
    {
        try
        {
            await events.PublishAsync(new SprintDemoChanged(projectId, sprintId));
            var message = await TryStartAsync(projectId, sprintId, claimed, cancellationToken);
            if (message is not null)
            {
                await RefuseAsync(projectId, sprintId, message, cancellationToken);
            }
        }
        catch (Exception failed)
        {
            logger.LogError(failed, "The waiting demo of sprint {SprintId} could not be started", sprintId);
            await SprintDemoAutomaticRun.StoreMessageAsync(dataSource, events, projectId, sprintId, SprintDemoAutomaticRun.FailedMessage, CancellationToken.None);
        }
    }

    // The message that says why nothing started, or null. The wait has no limit, so the requester may have left the project.
    private async Task<string?> TryStartAsync(Guid projectId, Guid sprintId, Claimed claimed, CancellationToken cancellationToken)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            if (!await connection.ExecuteScalarAsync<bool>(new CommandDefinition(Member, new { projectId, userId = claimed.UserId }, cancellationToken: cancellationToken)))
            {
                return RequesterLeftMessage;
            }
        }

        var (message, baseUrl) = await SprintDemoAutomaticRun.CheckAsync(dataSource, sessions, projectId, cancellationToken);
        return message
            ?? await SprintDemoAutomaticRun.StartSessionAsync(starter, projectId, sprintId, (claimed.Name, claimed.UserId, claimed.Via), baseUrl, cancellationToken);
    }

    private async Task RefuseAsync(Guid projectId, Guid sprintId, string message, CancellationToken cancellationToken)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            await connection.ExecuteAsync(new CommandDefinition(Refuse, new { message, sprintId }, cancellationToken: cancellationToken));
        }

        await events.PublishAsync(new SprintDemoChanged(projectId, sprintId));
    }

    // ButtonUserId is set when the button asked: its request is recorded with the hold.
    public sealed record Held(Guid ProjectId, Guid SprintId, Guid? ButtonUserId);

    private sealed record Claimed(string Name, Guid UserId, string Via);
}
