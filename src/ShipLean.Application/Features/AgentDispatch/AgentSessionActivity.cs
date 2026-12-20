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

    public async Task<bool> CreatorMayActAsync(Guid creatorId, Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            """
            SELECT EXISTS (
                SELECT 1 FROM app_user u
                JOIN project_member m ON m.user_id = u.id AND m.project_id = @projectId AND m.archived_at IS NULL
                WHERE u.id = @creatorId AND u.disabled_at IS NULL)
            """, new { creatorId, projectId }, cancellationToken: cancellationToken));
    }
}
