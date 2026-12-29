using System.Data.Common;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Usage;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// Finishes a run: applies a kept close or moves the item to the state the agent named, else ends the run with why it stayed.
// Each try reads without locks, decides, and writes only if nothing it decided on has changed by the time it holds the locks
// (work item, then session, then run). Otherwise it starts again, so two settlers, a person's move, a merged pull request, a
// late answer and a Stop can all happen at once.
public sealed class AutomationSettler(
    NpgsqlDataSource dataSource,
    IServiceScopeFactory scopes,
    IHeldCloses heldCloses,
    IProjectEvents events,
    IUsageEvents usage,
    TimeProvider time,
    ILogger<AutomationSettler> logger) : IAutomationSettler
{
    // The first try and three more.
    private const int Tries = 4;

    private const string StatusClaimed = "claimed";
    private const string ClosingNamed = "named";
    private const string ClosingUnreadable = "unreadable";

    public Task SettleForSessionAsync(Guid sessionId, CancellationToken cancellationToken = default)
        => InBackgroundAsync(
            async () =>
            {
                Guid? runId;
                await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
                {
                    runId = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
                        "SELECT id FROM automation_run WHERE session_id = @sessionId AND ended_at IS NULL", new { sessionId }, cancellationToken: cancellationToken));
                }

                if (runId is { } id)
                {
                    await SettleRunAsync(id, cancellationToken);
                }
            },
            cancellationToken);

    public Task SettleAsync(Guid runId, CancellationToken cancellationToken = default)
        => InBackgroundAsync(() => SettleRunAsync(runId, cancellationToken), cancellationToken);

    // A settle can be reached from a request (an answer, a Stop). It runs without that request's context, so the writes take no
    // user or agent from it and the events carry no tab's client id. A failure leaves the run open for the sweeper.
    private async Task InBackgroundAsync(Func<Task> settle, CancellationToken cancellationToken)
    {
        Task running;
        using (ExecutionContext.SuppressFlow())
        {
            running = Task.Run(settle, cancellationToken);
        }

        try
        {
            await running;
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Could not finish an automation run; it stays open");
        }
    }

    private async Task SettleRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < Tries; attempt++)
        {
            if (await TrySettleAsync(runId, cancellationToken))
            {
                return;
            }
        }

        logger.LogWarning("Automation run {RunId} kept changing while it was being finished; it stays open", runId);
    }

    // False when something changed under this try, so it has to start again.
    private async Task<bool> TrySettleAsync(Guid runId, CancellationToken cancellationToken)
    {
        var run = await ReadAsync(runId, cancellationToken);
        var now = time.GetUtcNow();
        // Ended already, or nothing to finish yet: the agent is still at work or may still start, and the run has not expired.
        if (run is null || (!run.SessionIsOver && !run.IsClaimWithClose && run.LockUntil > now))
        {
            return true;
        }

        var close = run.Webhook is null ? null : await StillDueAsync(run.WorkItemId, cancellationToken);
        run = run with { CloseTo = close };
        var outcome = close is { } closeTo ? new Outcome(AutomationEndReason.Closed, closeTo) : await OutcomeOfAsync(run, now, cancellationToken);
        return outcome.MoveTo is { } target
            ? await MoveAsync(run, outcome.Reason, target, cancellationToken)
            : await EndAsync(run, outcome.Reason, null, cancellationToken);
    }

    // How the run ends when no close was kept: only a session that completed in time may move the item.
    private async Task<Outcome> OutcomeOfAsync(Run run, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (run.StopRequestedAt is not null || run.SessionState == AgentSessionStates.Canceled)
        {
            return new(AutomationEndReason.Stopped);
        }

        if (run.SessionState == AgentSessionStates.Failed)
        {
            return new(AutomationEndReason.Failed);
        }

        if (run.SessionState == AgentSessionStates.Stale)
        {
            return new(AutomationEndReason.Stale);
        }

        if (run.LockUntil <= now)
        {
            return new(AutomationEndReason.Expired);
        }

        // A claim is only settled when it keeps a close: here that close is no longer due, and no agent started.
        if (run.Status == StatusClaimed)
        {
            return new(AutomationEndReason.NotStarted);
        }

        if (run.ClosingKind == ClosingUnreadable)
        {
            return new(AutomationEndReason.BadBlock);
        }

        if (run.ClosingKind != ClosingNamed)
        {
            return new(AutomationEndReason.Stayed);
        }

        var type = Enum.Parse<WorkItemTypeId>(run.Type, ignoreCase: true);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var states = await StateLocks.StatesAsync(connection, run.ProjectId, null, cancellationToken);
        if (ClosingState.Match(run.NextStateText!, states, type) is not { } state)
        {
            return new(AutomationEndReason.UnknownState);
        }

        return state.Id == run.StateId ? new(AutomationEndReason.SameState) : new(AutomationEndReason.Moved, state.Id);
    }

    // Moves the item and ends the run in one write. The lock behind the store ends an own run itself; the hook ends it when the
    // store had no state to change.
    private async Task<bool> MoveAsync(Run run, AutomationEndReason reason, Guid target, CancellationToken cancellationToken)
    {
        var changedMeanwhile = false;
        var endedByHook = false;
        async Task CheckAsync(DbTransaction transaction, CancellationToken token)
        {
            if (!await IsUnchangedAsync(transaction, run, token))
            {
                changedMeanwhile = true;
                throw ApiException.Conflict("The automation run changed while it was being finished.");
            }
        }

        async Task EndRunAsync(DbTransaction transaction, CancellationToken token)
            => endedByHook = await AutomationRunWrites.EndAsync(transaction, run.Id, reason, time.GetUtcNow(), nextStateId: target);

        var options = reason == AutomationEndReason.Closed
            ? WriteOptions.FromWebhook(run.Webhook!, EndRunAsync) with { AutomationRunId = run.Id, BeforePatch = CheckAsync }
            : WriteOptions.FromAutomation(run.Id, run.StartedBy, run.AgentName ?? AutomationTexts.UnnamedAgent) with { InTransaction = EndRunAsync, BeforePatch = CheckAsync };
        WriteOutcome written;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            written = await scope.ServiceProvider.GetRequiredService<IWorkItemStore>().PatchAsync(
                run.WorkItemId, new WorkItemPatch(run.Revision, new WorkItemChanges { State = new FieldSet<Guid>(target) }), options, cancellationToken);
        }
        catch (ApiException) when (changedMeanwhile)
        {
            return false;
        }
        catch (ApiException refused)
        {
            logger.LogWarning(refused, "The item of automation run {RunId} could not be moved", run.Id);
            return await EndAsync(run, AutomationEndReason.MoveRefused, target, cancellationToken);
        }

        if (written.Written is null)
        {
            return false;
        }

        if (endedByHook)
        {
            await events.PublishAsync(new StateLockChanged(run.ProjectId, run.WorkItemId, false));
        }

        Track(run, reason);
        return true;
    }

    // Ends the run and leaves the item where it is.
    private async Task<bool> EndAsync(Run run, AutomationEndReason reason, Guid? nextStateId, CancellationToken cancellationToken)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "SELECT 1 FROM work_item WHERE id = @WorkItemId FOR UPDATE", new { run.WorkItemId }, transaction, cancellationToken: cancellationToken));
            if (!await IsUnchangedAsync(transaction, run, cancellationToken))
            {
                return false;
            }

            await AutomationRunWrites.EndAsync(transaction, run.Id, reason, time.GetUtcNow(), nextStateId: nextStateId);
            await transaction.CommitAsync(cancellationToken);
        }

        await events.PublishAsync(new StateLockChanged(run.ProjectId, run.WorkItemId, false));
        Track(run, reason);
        return true;
    }

    // Locks the session and then the run (the caller holds the item's row), and says whether both are still what was decided on.
    private async Task<bool> IsUnchangedAsync(DbTransaction transaction, Run run, CancellationToken cancellationToken)
    {
        var connection = transaction.Connection!;
        var session = await connection.QuerySingleOrDefaultAsync<SessionNow>(new CommandDefinition(
            "SELECT state, stop_requested_at AS stopRequestedAt FROM agent_session WHERE id = @SessionId FOR UPDATE",
            new { run.SessionId }, transaction, cancellationToken: cancellationToken));
        var now = await connection.QuerySingleOrDefaultAsync<RunNow>(new CommandDefinition(
            """
            SELECT status, session_id AS sessionId, closing_kind AS closingKind, next_state_text AS nextStateText, pending_close_webhook AS webhook
            FROM automation_run WHERE id = @Id AND ended_at IS NULL FOR UPDATE
            """,
            new { run.Id }, transaction, cancellationToken: cancellationToken));
        if (now != new RunNow(run.Status, run.SessionId, run.ClosingKind, run.NextStateText, run.Webhook)
            || session?.State != run.SessionState || session?.StopRequestedAt != run.StopRequestedAt)
        {
            return false;
        }

        // A kept close is asked about again, with the item locked: a merge, a reopened pull request or a replaced Completed state
        // can change the answer and leave the run as it was.
        return run.Webhook is null || await heldCloses.StillDueAsync(run.WorkItemId, transaction, cancellationToken) == run.CloseTo;
    }

    // Null when the run has ended. One statement, so the run, its session and the item's revision belong together.
    private async Task<Run?> ReadAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Run>(new CommandDefinition(
            """
            SELECT r.id, r.work_item_id AS workItemId, r.project_id AS projectId, r.status, r.session_id AS sessionId, r.lock_until AS lockUntil,
                   r.chain_depth AS chainDepth, r.started_by AS startedBy, r.closing_kind AS closingKind, r.next_state_text AS nextStateText,
                   r.pending_close_webhook AS webhook, s.state AS sessionState, s.stop_requested_at AS stopRequestedAt,
                   w.revision, w.state_id AS stateId, w.type, coalesce(sc.name, rc.name) AS agentName
            FROM automation_run r
            JOIN work_item w ON w.id = r.work_item_id
            LEFT JOIN agent_session s ON s.id = r.session_id
            LEFT JOIN agent_connection sc ON sc.id = s.connection_id
            LEFT JOIN agent_connection rc ON rc.id = r.connection_id
            WHERE r.id = @runId AND r.ended_at IS NULL
            """,
            new { runId }, cancellationToken: cancellationToken));
    }

    // Asked again now, because the agent may have opened another pull request since the merge. Reads only.
    private async Task<Guid?> StillDueAsync(Guid workItemId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        return await heldCloses.StillDueAsync(workItemId, transaction, cancellationToken);
    }

    private void Track(Run run, AutomationEndReason reason)
    {
        var outcome = reason switch
        {
            AutomationEndReason.Moved or AutomationEndReason.Closed or AutomationEndReason.Stayed or AutomationEndReason.SameState => UsageOutcome.Ok,
            AutomationEndReason.Stopped or AutomationEndReason.Stale or AutomationEndReason.Expired => UsageOutcome.Cancelled,
            _ => UsageOutcome.Error,
        };
        usage.Track(new UsageEvent(
            UsageEventNames.AutomationFinished, UsageSurface.System, UsageActor.System, run.ProjectId, 1, outcome, null, null,
            $"system:{nameof(AutomationSettler)}", time.GetUtcNow(),
            new Dictionary<string, object> { [UsageProps.AutomationOutcome] = JsonNamingPolicy.CamelCase.ConvertName(reason.ToString()), [UsageProps.ChainDepth] = run.ChainDepth }));
    }

    // MoveTo: the state the item has to go to; null when it stays.
    private sealed record Outcome(AutomationEndReason Reason, Guid? MoveTo = null);

    private sealed record Run(
        Guid Id, Guid WorkItemId, Guid ProjectId, string Status, Guid? SessionId, DateTimeOffset LockUntil, int ChainDepth, Guid StartedBy,
        string? ClosingKind, string? NextStateText, string? Webhook, string? SessionState, DateTimeOffset? StopRequestedAt,
        int Revision, Guid StateId, string Type, string? AgentName)
    {
        // Where the kept close takes the item, as decided on; null when there is none or it is not due.
        public Guid? CloseTo { get; init; }

        public bool IsClaimWithClose => Status == StatusClaimed && Webhook is not null;

        public bool SessionIsOver => StopRequestedAt is not null
            || SessionState is AgentSessionStates.Completed or AgentSessionStates.Failed or AgentSessionStates.Canceled or AgentSessionStates.Stale;
    }

    private sealed record SessionNow(string State, DateTimeOffset? StopRequestedAt);

    private sealed record RunNow(string Status, Guid? SessionId, string? ClosingKind, string? NextStateText, string? Webhook);
}
