using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.Demos.Reads;

// The demo item's latest session (a live one first), with the body of its last response or error. SprintDemoReader and SprintDemoStates
// both read it, so the Demo tab and the status-only read give one status.
internal static class SprintDemoLatestSession
{
    public static async Task<SprintDemoSessionRow?> ReadAsync(NpgsqlConnection connection, Guid itemId, CancellationToken cancellationToken)
        => await connection.QuerySingleOrDefaultAsync<SprintDemoSessionRow>(new CommandDefinition(
            $"""
            SELECT s.state, s.state IN {AgentSessionLiveStates.Sql} AS live, coalesce(s.ended_at, s.last_activity_at) AS endedAt, s.end_reason AS endReason,
                   s.end_detail AS endDetail, last.body AS message
            FROM agent_session s
            LEFT JOIN LATERAL (
                SELECT a.body FROM agent_activity a
                WHERE a.session_id = s.id AND a.type IN ('response', 'error') AND a.replaced_at IS NULL
                ORDER BY a.created_at DESC, a.id DESC LIMIT 1
            ) last ON true
            WHERE s.work_item_id = @itemId AND s.mode <> 'design'
            ORDER BY (s.state IN {AgentSessionLiveStates.Sql}) DESC, s.created_at DESC, s.id DESC LIMIT 1
            """,
            new { itemId }, cancellationToken: cancellationToken));
}
