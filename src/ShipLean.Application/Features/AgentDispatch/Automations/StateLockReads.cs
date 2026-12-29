using System.Data.Common;
using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Refs;
using ShipLean.Core;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// Who holds an item's state and what a run did with it, one query a call. Labels are in the viewer's zone.
public sealed class StateLockReads(NpgsqlDataSource dataSource, TimeProvider clock, IViewerZone viewerZone) : IStateLockReads
{
    // The runs that hold one of the items now. The agent is the session's connection, else the run's.
    private const string HeldSql =
        $"""
        SELECT r.work_item_id AS workItemId, w.key, coalesce(sc.name, rc.name) AS agentName, r.phase, r.claimed_at AS claimedAt, r.session_id AS sessionId,
               current.name AS state, moved_from.name AS fromState, moved_to.name AS toState
        FROM automation_run r
        JOIN work_item w ON w.id = r.work_item_id
        JOIN state current ON current.id = w.state_id
        JOIN state moved_from ON moved_from.id = r.from_state_id
        JOIN state moved_to ON moved_to.id = r.to_state_id
        LEFT JOIN agent_session s ON s.id = r.session_id
        LEFT JOIN agent_connection sc ON sc.id = s.connection_id
        LEFT JOIN agent_connection rc ON rc.id = r.connection_id
        WHERE r.work_item_id = ANY(@itemIds) AND {AutomationRunSql.Held}
        """;

    // The ended runs and the ones still holding; a leftover run is neither and has nothing to say.
    private const string SessionsSql =
        $"""
        SELECT r.session_id AS sessionId, {AutomationRunSql.Held} AS held, r.end_reason AS endReason, r.closing_kind AS closingKind,
               r.next_state_text AS nextStateText, r.chain_stopped AS chainStopped, r.pending_close_webhook AS webhook, w.type,
               moved_to.name AS state, next.name AS nextState
        FROM automation_run r
        JOIN work_item w ON w.id = r.work_item_id
        JOIN state moved_to ON moved_to.id = r.to_state_id
        LEFT JOIN state next ON next.id = r.next_state_id
        LEFT JOIN agent_session s ON s.id = r.session_id
        WHERE r.session_id = ANY(@sessionIds) AND (r.ended_at IS NOT NULL OR {AutomationRunSql.Held})
        """;

    // The live session that was asked to stop, and the item's newest run with whether a session came after it and whether the item
    // is still where that run's move put it. Design sessions have
    // their own slot and never block an automation, so neither lookup counts them.
    private const string NoticeSql =
        $"""
        SELECT stopping.id AS stoppingSessionId, stopping.name AS stoppingAgent, run.end_reason AS endReason, run.block, run.state AS toState,
               coalesce(run.overtaken, false) AS newerSession, coalesce(run.in_to_state, false) AS inToState
        FROM (SELECT 1) one
        LEFT JOIN LATERAL (
            SELECT s.id, c.name
            FROM agent_session s LEFT JOIN agent_connection c ON c.id = s.connection_id
            WHERE s.work_item_id = @itemId AND s.mode <> 'design' AND s.state IN {AgentSessionStates.LiveSql} AND s.stop_requested_at IS NOT NULL
            ORDER BY s.created_at DESC LIMIT 1
        ) stopping ON true
        LEFT JOIN LATERAL (
            SELECT r.end_reason, r.block, t.name AS state, w.state_id = r.to_state_id AS in_to_state,
                   EXISTS (SELECT 1 FROM agent_session n WHERE n.work_item_id = r.work_item_id AND n.mode <> 'design' AND n.created_at > r.claimed_at) AS overtaken
            FROM automation_run r JOIN work_item w ON w.id = r.work_item_id JOIN state t ON t.id = r.to_state_id
            WHERE r.work_item_id = @itemId
            ORDER BY r.claimed_at DESC, r.id DESC LIMIT 1
        ) run ON true
        """;

    public async Task<IReadOnlyDictionary<Guid, HeldState>> HeldAsync(IReadOnlyCollection<Guid> itemIds, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var rows = await ReadHeldAsync(itemIds, now, transaction, cancellationToken);
        return rows.ToDictionary(
            row => row.WorkItemId,
            row =>
            {
                var agent = NameOf(row);
                return new HeldState(row.WorkItemId, row.Key, agent, AutomationTexts.RefusedMove(row.Key, row.State, agent, SinceLabel(row.ClaimedAt, now)));
            });
    }

    public async Task<IReadOnlyDictionary<Guid, StateLockDto>> ForItemsAsync(IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var rows = await ReadHeldAsync(itemIds, now, null, cancellationToken);
        return rows.ToDictionary(
            row => row.WorkItemId,
            row => new StateLockDto(
                NameOf(row), row.Phase, row.ClaimedAt, SinceLabel(row.ClaimedAt, now), $"{row.FromState} → {row.ToState}", StartedLabel(row.ClaimedAt, now), row.SessionId));
    }

    public async Task<IReadOnlyDictionary<Guid, AutomationSessionView>> ForSessionsAsync(IReadOnlyCollection<Guid> sessionIds, CancellationToken cancellationToken = default)
    {
        if (sessionIds.Count == 0)
        {
            return new Dictionary<Guid, AutomationSessionView>();
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<SessionRow>(new CommandDefinition(
            SessionsSql, new { sessionIds = sessionIds.ToArray(), now = clock.GetUtcNow() }, cancellationToken: cancellationToken));
        return rows.ToDictionary(row => row.SessionId, row => new AutomationSessionView(row.Held, Result(row)));
    }

    public async Task<string?> NoticeAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleAsync<NoticeRow>(new CommandDefinition(NoticeSql, new { itemId }, cancellationToken: cancellationToken));
        if (row.StoppingSessionId is not null)
        {
            return AutomationTexts.Stopping(row.StoppingAgent ?? AutomationTexts.UnnamedAgent);
        }

        if (row.NewerSession || !row.InToState || row.EndReason is null || Parse<AutomationEndReason>(row.EndReason) != AutomationEndReason.NotStarted)
        {
            return null;
        }

        return AutomationTexts.NotStarted(row.ToState!, row.Block is null ? null : Parse<AgentStartBlock>(row.Block));
    }

    private async Task<IEnumerable<HeldRow>> ReadHeldAsync(IReadOnlyCollection<Guid> itemIds, DateTimeOffset now, DbTransaction? transaction, CancellationToken cancellationToken)
    {
        if (itemIds.Count == 0)
        {
            return [];
        }

        var command = new CommandDefinition(HeldSql, new { itemIds = itemIds.ToArray(), now }, transaction, cancellationToken: cancellationToken);
        if (transaction is not null)
        {
            return await transaction.Connection!.QueryAsync<HeldRow>(command);
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QueryAsync<HeldRow>(command);
    }

    // What an ended run did with the item. A run that failed, was stopped or overtaken, or ran out of time before the agent
    // answered has nothing to add to the session's own end text.
    private static AutomationResultDto? Result(SessionRow row)
    {
        if (row.EndReason is null)
        {
            return null;
        }

        AutomationResultDto? result = Parse<AutomationEndReason>(row.EndReason) switch
        {
            AutomationEndReason.Moved => AutomationTexts.Moved(row.State, row.NextState!),
            AutomationEndReason.Stayed => AutomationTexts.NoneNamed(row.State),
            AutomationEndReason.BadBlock => AutomationTexts.Unreadable(row.State),
            AutomationEndReason.UnknownState => AutomationTexts.UnknownState(row.NextStateText!, WorkItemTypeRules.Name(Parse<WorkItemTypeId>(row.Type)), row.State),
            AutomationEndReason.SameState => AutomationTexts.SameState(row.State),
            AutomationEndReason.MoveRefused => AutomationTexts.MoveRefused(row.NextState ?? row.NextStateText!, row.State),
            AutomationEndReason.Closed => AutomationTexts.Closed(row.NextState!, row.Webhook!),
            AutomationEndReason.Stale or AutomationEndReason.Expired when row.ClosingKind == "named" => AutomationTexts.TooLate(row.NextStateText!),
            _ => null,
        };
        return result is null ? null : AutomationTexts.WithChain(result, row.ChainStopped);
    }

    private static string NameOf(HeldRow row) => row.AgentName ?? AutomationTexts.UnnamedAgent;

    private bool IsToday(DateTimeOffset at, DateTimeOffset now) => DisplayDate.DayOf(at, viewerZone.Zone) == DisplayDate.Today(now, viewerZone.Zone);

    private string SinceLabel(DateTimeOffset at, DateTimeOffset now)
        => IsToday(at, now) ? DisplayDate.Time(at, viewerZone.Zone) : DisplayDate.DayClock(at, viewerZone.Zone);

    private string StartedLabel(DateTimeOffset at, DateTimeOffset now)
        => IsToday(at, now) ? $"today {DisplayDate.Time(at, viewerZone.Zone)}" : DisplayDate.DayClock(at, viewerZone.Zone);

    private static T Parse<T>(string value)
        where T : struct, Enum
        => Enum.Parse<T>(value, ignoreCase: true);

    private sealed record HeldRow(
        Guid WorkItemId, string Key, string? AgentName, string Phase, DateTimeOffset ClaimedAt, Guid? SessionId, string State, string FromState, string ToState);

    private sealed record SessionRow(
        Guid SessionId, bool Held, string? EndReason, string? ClosingKind, string? NextStateText, string? ChainStopped, string? Webhook, string Type, string State, string? NextState);

    private sealed record NoticeRow(Guid? StoppingSessionId, string? StoppingAgent, string? EndReason, string? Block, string? ToState, bool NewerSession, bool InToState);
}
