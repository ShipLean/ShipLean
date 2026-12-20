using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

// Moves a live session's last activity, the column the stale sweeper reads, when its agent calls ShipLean with a session token, so an agent
// that is reporting is never swept stale. An ended session is left as it is.
public sealed class AgentSessionActivity(NpgsqlDataSource dataSource, TimeProvider time) : IAgentSessionActivity
{
    public async Task TouchAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            $"UPDATE agent_session SET last_activity_at = @now WHERE id = @sessionId AND state IN {AgentSessionStates.LiveSql}",
            new { sessionId, now = time.GetUtcNow() }, cancellationToken: cancellationToken));
    }
}
