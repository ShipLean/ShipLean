using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

// A cursor-cloud session whose run is going (run_started_at is set: the run has left starting) but whose agent has never called ShipLean
// (agent_contacted_at is still null) 10 minutes later is failed at once, with end reason agentError, so a bad agent setup shows in a few
// minutes. A run still starting has no run_started_at and is left to the run watcher's own 15-minute rule. Other connection types are never
// touched. One idempotent UPDATE, safe on every instance and on every pass; the session's queued deliveries are dropped with it.
public sealed class AgentUnreachableSweeper(NpgsqlDataSource dataSource, AgentSessionNotifier notifier, TimeProvider time)
{
    public static readonly TimeSpan Silence = TimeSpan.FromMinutes(10);

    public const string Detail = "The agent couldn't reach ShipLean within 10 minutes of its run starting.";

    private const string Sql =
        $"""
        WITH ended AS (
            UPDATE agent_session s
            SET state = 'failed', ended_at = @now, end_reason = @reason, end_detail = @detail
            FROM agent_connection c
            WHERE c.id = s.connection_id AND c.type = @type
              AND s.state IN {AgentSessionStates.LiveSql}
              AND s.run_started_at IS NOT NULL AND s.run_started_at <= @cutoff AND s.agent_contacted_at IS NULL
            RETURNING s.id),
        dropped AS (
            UPDATE agent_delivery d SET status = 'failed', claimed_until = NULL, last_error = 'The session failed.'
            FROM ended WHERE d.session_id = ended.id AND d.status = 'pending')
        SELECT id FROM ended
        """;

    // Returns how many sessions it failed.
    public async Task<int> SweepAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var failed = (await connection.QueryAsync<Guid>(new CommandDefinition(
            Sql,
            new { now, cutoff = now - Silence, reason = AgentEndReasons.AgentError, detail = Detail, type = AgentConnectionTypes.CursorCloud },
            cancellationToken: cancellationToken))).ToList();
        foreach (var id in failed)
        {
            await notifier.ChangedAsync(id, AgentSessionStates.Failed);
        }

        return failed.Count;
    }
}
