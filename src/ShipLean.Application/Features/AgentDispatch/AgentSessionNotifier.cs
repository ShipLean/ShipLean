using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.AgentDispatch;

// The one place that says "this session or its activity changed". A ritual's session has no work item: it announces RitualChanged instead. Every commit that changes a session or writes an activity
// calls it afterwards (session creation, B3's deliveries and prompts, C2's mutations). It publishes AgentSessionChanged so open
// work item pages refetch their Agent panel. The commit has already happened, so a failure here is logged and never thrown.
// Background callers run under ExecutionContext.SuppressFlow(), so the event carries no tab's client id.
// A caller whose commit moved the session to a terminal state passes that state as endedState, and the notifier tracks agent_session.finished once,
// with the end_reason that commit wrote (unknown if a writer left it null, so the measure shows the gap). A stale session is not
// terminal (it can revive), so its callers pass no endedState and it is never counted.
// A session that a board automation started also moves its run: the run's phase follows the live session, and a session that ended, went
// stale or was asked to stop has its run settled. The settler is lazy, as the end hooks are: it writes through the store, which publishes events.
public sealed class AgentSessionNotifier(
    NpgsqlDataSource dataSource, IProjectEvents events, IUsageEvents usage, Lazy<IAgentSessionEndHooks> endHooks, Lazy<IAutomationSettler> settler, TimeProvider time,
    ILogger<AgentSessionNotifier> logger)
{
    public async Task ChangedAsync(Guid sessionId, string? endedState = null)
    {
        logger.LogDebug("Agent session {SessionId} changed", sessionId);
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync();
            var ids = await connection.QuerySingleOrDefaultAsync<SessionIds>(new CommandDefinition(
                """
                SELECT coalesce(w.project_id, r.project_id) AS projectId, s.work_item_id AS workItemId, s.ritual_id AS ritualId, s.end_reason AS endReason, s.mode, s.design_name AS designName,
                       (s.state <> 'working' OR s.stop_requested_at IS NOT NULL) AS designMoved
                FROM agent_session s LEFT JOIN work_item w ON w.id = s.work_item_id LEFT JOIN ritual r ON r.id = s.ritual_id
                WHERE s.id = @sessionId
                """,
                new { sessionId }));
            if (ids is not null)
            {
                if (ids.RitualId is { } ritualId)
                {
                    // A ritual's session has no item and no panel: the Rituals pages refetch the ritual.
                    await events.PublishAsync(new RitualChanged(ids.ProjectId, ritualId));
                }
                else if (ids.WorkItemId is { } workItemId)
                {
                    await events.PublishAsync(new AgentSessionChanged(ids.ProjectId, workItemId, sessionId));
                }
                // A design session's change (a stale sweep, a Stop, a failed delivery) also moves the design's batch, so an open review page refetches its agent section. A session that is working and not being stopped
                // only wrote a thought or an action, which moves nothing on the page, so it publishes nothing; the reply and refusal paths raise their own event (DesignAgentResults).
                if (ids.Mode == AgentSessionModes.Design && ids.DesignName is not null && ids.DesignMoved && ids.WorkItemId is { } designItem)
                {
                    await events.PublishAsync(new DesignReviewChanged(ids.ProjectId, designItem, ids.DesignName, DesignReviewChange.Batch, null));
                }

                if (endedState is not null && ids.Mode != AgentSessionModes.Design) // design sessions are not the Feature's agent runs
                {
                    TrackFinished(ids.ProjectId, endedState, ids.EndReason, ids.Mode);
                }
            }
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Could not publish AgentSessionChanged for agent session {SessionId}", sessionId);
        }

        await MoveRunAsync(sessionId);
        await RunEndHooksAsync(sessionId);
    }

    // A session without an open run costs the one lookup. A failure is logged and never thrown: the automation sweep picks the run up later.
    private async Task MoveRunAsync(Guid sessionId)
    {
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync();
            var run = await connection.QuerySingleOrDefaultAsync<SessionRun>(new CommandDefinition(
                $"""
                SELECT r.project_id AS projectId, coalesce(s.state IN {AgentSessionStates.LiveSql} AND s.stop_requested_at IS NULL, false) AS live
                FROM automation_run r JOIN agent_session s ON s.id = r.session_id
                WHERE r.session_id = @sessionId AND r.ended_at IS NULL
                """,
                new { sessionId }));
            if (run is null)
            {
                return;
            }

            if (!run.Live)
            {
                await settler.Value.SettleForSessionAsync(sessionId);
            }
            else if (await AutomationRunWrites.MovePhaseAsync(connection, sessionId) is { } workItemId)
            {
                await events.PublishAsync(new StateLockChanged(run.ProjectId, workItemId, true));
            }
        }
        catch (Exception failed)
        {
            logger.LogError(failed, "Could not move the automation run of agent session {SessionId}", sessionId);
        }
    }

    // A session that is terminal or stale is hooked once: one conditional UPDATE claims end_hook_at, so a second notification or another
    // instance finds it taken. A session that revives clears the claim (AgentReports), so its next end is hooked again.
    private async Task RunEndHooksAsync(Guid sessionId)
    {
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync();
            var claimed = await connection.QuerySingleOrDefaultAsync<AgentEndedSession>(new CommandDefinition(
                """
                UPDATE agent_session SET end_hook_at = @now
                WHERE id = @sessionId AND end_hook_at IS NULL AND state IN ('completed', 'failed', 'canceled', 'stale')
                RETURNING id AS sessionId, connection_id AS connectionId, external_agent_id AS externalAgentId, external_run_id AS externalRunId, state
                """,
                new { sessionId, now = time.GetUtcNow() }));
            if (claimed is not null)
            {
                await CallHookAsync(claimed);
            }
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Could not claim the end hook of agent session {SessionId}", sessionId);
        }
    }

    // A hook's failure is never thrown to the caller that ended the session, whatever it is: a hook's own timeout is a TaskCanceledException,
    // and the hook gets no token of the caller's, so a cancellation here is the hook's, not the caller's.
    private async Task CallHookAsync(AgentEndedSession claimed)
    {
        try
        {
            await endHooks.Value.SessionEndedAsync(claimed, CancellationToken.None);
        }
        catch (Exception failed)
        {
            logger.LogError(failed, "The end hook of agent session {SessionId} failed", claimed.SessionId);
        }
    }

    private void TrackFinished(Guid projectId, string endedState, string? endReason, string mode)
    {
        var outcome = endedState switch
        {
            AgentSessionStates.Completed => UsageOutcome.Ok,
            AgentSessionStates.Failed => UsageOutcome.Error,
            _ => UsageOutcome.Cancelled,
        };
        usage.Track(new UsageEvent(
            UsageEventNames.AgentSessionFinished, UsageSurface.System, UsageActor.System, projectId, 1, outcome, null, null,
            $"system:{nameof(AgentSessionNotifier)}", time.GetUtcNow(), new Dictionary<string, object> { [UsageProps.EndReason] = endReason ?? AgentEndReasons.Unknown, [UsageProps.AgentMode] = mode }));
    }

    private sealed record SessionRun(Guid ProjectId, bool Live);

    private sealed record SessionIds(Guid ProjectId, Guid? WorkItemId, Guid? RitualId, string? EndReason, string Mode, string? DesignName, bool DesignMoved);
}
