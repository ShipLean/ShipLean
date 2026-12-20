using Dapper;
using Npgsql;

namespace ShipLean.Application.Features.Mcp.Agents;

// The SQL behind get_work_item's agent_sessions and get_agent_session's access check. Access is the caller's job: the item id
// passed in was resolved through the MCP item resolver first.
public sealed class AgentSessionMcpReads(NpgsqlDataSource dataSource)
{
    // The newest sessions of an item, newest first.
    public async Task<IReadOnlyList<AgentSessionRow>> NewestAsync(Guid itemId, int count, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<AgentSessionRow>(new CommandDefinition(
            """
            SELECT s.id, c.name AS connection, s.state, s.created_at AS started, s.ended_at AS ended, s.end_reason AS endReason, s.end_detail AS endDetail
            FROM agent_session s
            JOIN agent_connection c ON c.id = s.connection_id
            WHERE s.work_item_id = @itemId AND s.mode <> 'design'
            ORDER BY s.created_at DESC, s.id DESC
            LIMIT @count
            """,
            new { itemId, count }, cancellationToken: cancellationToken));
        return [.. rows];
    }

    // The key of the item a session belongs to, when the user is a member of its project; null for an unknown session and for one in
    // a project the user is not in, so the two cannot be told apart.
    public async Task<string?> ItemKeyOfAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            """
            SELECT w.key FROM agent_session s JOIN work_item w ON w.id = s.work_item_id
            JOIN project_member m ON m.project_id = w.project_id AND m.user_id = @userId AND m.archived_at IS NULL
            WHERE s.id = @sessionId
            """,
            new { sessionId, userId }, cancellationToken: cancellationToken));
    }

    // The ritual a session belongs to, with its project and the run it is the session of; null when the session is not a ritual's. It says nothing
    // about who may read it: the tool checks the user's role in ProjectId, and answers an outsider as it answers an unknown id.
    public async Task<RitualSessionRef?> RitualOfAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<RitualSessionRef>(new CommandDefinition(
            """
            SELECT r.project_id AS projectId, p.key AS projectKey, r.id AS ritualId, r.name AS ritual, rr.id AS runId
            FROM agent_session s JOIN ritual r ON r.id = s.ritual_id JOIN project p ON p.id = r.project_id
            JOIN ritual_run rr ON rr.agent_session_id = s.id
            WHERE s.id = @sessionId AND s.mode = 'ritual'
            """,
            new { sessionId }, cancellationToken: cancellationToken));
    }
}
