using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Rendering;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// Opens the agent session of a claimed run that still holds its item; an older claim is left for the sweeper to give up. The
// trigger and the sweeper may start the same run at once: the session is written only while the run is still claimed, and only a
// claimed run is ever given up. A claim that keeps a merged pull request's close is not given up here: the settler finishes it.
public sealed class AutomationStarter(
    NpgsqlDataSource dataSource, AgentSessionStarter sessions, IAutomationSettler settler, IProjectEvents events, IUsageEvents usage,
    TimeProvider time, ILogger<AutomationStarter> logger) : IAutomationStarter
{
    private const string ClaimedSql =
        $"""
        SELECT r.project_id AS projectId, r.work_item_id AS workItemId, r.started_by AS startedBy, r.connection_id AS connectionId,
               r.prompt, r.transition_id AS transitionId, r.chain_depth AS chainDepth, w.type,
               moved_from.name AS fromState, moved_to.name AS toState
        FROM automation_run r
        JOIN work_item w ON w.id = r.work_item_id
        JOIN state moved_from ON moved_from.id = r.from_state_id
        JOIN state moved_to ON moved_to.id = r.to_state_id
        LEFT JOIN agent_session s ON s.id = r.session_id
        WHERE r.id = @runId AND r.status = 'claimed' AND {AutomationRunSql.Held}
        """;

    public async Task StartForItemAsync(Guid workItemId, CancellationToken cancellationToken = default)
    {
        Guid? runId;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            runId = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT id FROM automation_run WHERE work_item_id = @workItemId AND status = 'claimed'",
                new { workItemId }, cancellationToken: cancellationToken));
        }

        if (runId is { } id)
        {
            await StartAsync(id, cancellationToken);
        }
    }

    public async Task StartAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        if (await LoadAsync(runId, cancellationToken) is not { } run)
        {
            return;
        }

        var outcome = await sessions.StartAutomationAsync(
            run.WorkItemId, run.StartedBy, run.ConnectionId, run.Guidance, run.Transition,
            (transaction, sessionId, _) => AutomationRunWrites.MarkRunningAsync(transaction, runId, sessionId), cancellationToken);
        if (outcome.SessionId is not null)
        {
            usage.Track(new UsageEvent(
                UsageEventNames.AgentSessionOpened, UsageSurface.System, UsageActor.System, run.ProjectId, 1, UsageOutcome.Ok, null, null,
                $"system:{nameof(AgentTrigger)}", time.GetUtcNow(), new Dictionary<string, object>()));
        }

        if (outcome.Block is { } block)
        {
            await GiveUpAsync(run, block, cancellationToken);
        }
    }

    // The claimed run, with what its session is told. Null when it is no longer claimed, or too old to start.
    private async Task<Start?> LoadAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<RunRow>(new CommandDefinition(
            ClaimedSql, new { runId, now = time.GetUtcNow() }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return null;
        }

        var type = Enum.Parse<WorkItemTypeId>(row.Type, ignoreCase: true);
        var states = await StateLocks.StatesAsync(connection, row.ProjectId, null, cancellationToken);
        var closing = ClosingState.Guidance(WorkItemTypeRules.Name(type), [.. ClosingState.Allowed(states, type).Select(s => s.Name)]);
        var guidance = string.IsNullOrWhiteSpace(row.Prompt) ? closing : $"{row.Prompt}\n\n{closing}";

        // An any-state transition says "Any", as its context always has; else the state the item was moved from.
        var settings = await connection.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT settings::text FROM board WHERE project_id = @projectId AND level = @level",
            new { projectId = row.ProjectId, level = TransitionStates.BoardLevel(type) }, cancellationToken: cancellationToken));
        var transition = settings is null ? null
            : JsonSerializer.Deserialize<BoardSettingsJson>(settings, PersistedJson.Options)!.Transitions.FirstOrDefault(t => t.Id == row.TransitionId);
        var from = transition is not null && TransitionStates.FromsOf(transition).Count == 0 ? "Any" : row.FromState;

        return new Start(
            runId, row.ProjectId, row.WorkItemId, row.StartedBy, row.ConnectionId, row.ChainDepth, guidance, new AgentTransitionInput(from, row.ToState));
    }

    // No agent can start. When the claim is not given up here, another start of it won (and the block came from that), or it keeps
    // a close: the settler leaves the first alone and finishes the second.
    private async Task GiveUpAsync(Start run, AgentStartBlock block, CancellationToken cancellationToken)
    {
        bool ended;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            ended = await AutomationRunWrites.EndClaimedAsync(transaction, run.RunId, block, time.GetUtcNow());
            await transaction.CommitAsync(cancellationToken);
        }

        if (!ended)
        {
            await settler.SettleAsync(run.RunId, cancellationToken);
            return;
        }

        await events.PublishAsync(new StateLockChanged(run.ProjectId, run.WorkItemId, false));
        usage.Track(new UsageEvent(
            UsageEventNames.AutomationFinished, UsageSurface.System, UsageActor.System, run.ProjectId, 1, UsageOutcome.Error, null, null,
            $"system:{nameof(AutomationStarter)}", time.GetUtcNow(), new Dictionary<string, object>
            {
                [UsageProps.AutomationOutcome] = JsonNamingPolicy.CamelCase.ConvertName(nameof(AutomationEndReason.NotStarted)),
                [UsageProps.ChainDepth] = run.ChainDepth,
            }));
        if (block == AgentStartBlock.LiveSession)
        {
            logger.LogDebug("No agent session for work item {WorkItemId}: {Block}", run.WorkItemId, block);
        }
        else
        {
            logger.LogWarning("No agent session for work item {WorkItemId}: {Block}", run.WorkItemId, block);
        }
    }

    private sealed record RunRow(
        Guid ProjectId, Guid WorkItemId, Guid StartedBy, Guid? ConnectionId, string Prompt, string TransitionId, int ChainDepth, string Type,
        string FromState, string ToState);

    private sealed record Start(
        Guid RunId, Guid ProjectId, Guid WorkItemId, Guid StartedBy, Guid? ConnectionId, int ChainDepth, string Guidance, AgentTransitionInput Transition);
}
