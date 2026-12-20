using Dapper;
using Npgsql;
using ShipLean.Application.Features.Agents.Stores;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch.Sessions;

// Session tokens: 32 random bytes with the shl_as_ prefix, stored as their SHA-256 only. A token is live while its session is.
public sealed class AgentSessionTokens(NpgsqlDataSource dataSource, TimeProvider time) : IAgentSessionTokens
{
    private const string FindSql =
        $"""
        SELECT s.id AS SessionId, s.work_item_id AS WorkItemId, w.project_id AS ProjectId, s.created_by AS CreatorId, c.name AS ConnectionName
        FROM agent_session_token t
        JOIN agent_session s ON s.id = t.session_id
        JOIN work_item w ON w.id = s.work_item_id
        JOIN agent_connection c ON c.id = s.connection_id
        WHERE t.hash = @hash AND s.state IN {AgentSessionLiveStates.Sql}
        """;

    public async Task<string> IssueAsync(Guid sessionId, CancellationToken ct = default)
    {
        var token = AgentSessionTools.TokenPrefix + StoreSecrets.New();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO agent_session_token (hash, session_id, created_at) VALUES (@hash, @sessionId, @now)",
            new { hash = StoreSecrets.Hash(token), sessionId, now = time.GetUtcNow() }, cancellationToken: ct));
        return token;
    }

    public async Task<AgentSessionTokenIdentity?> FindLiveAsync(string token, CancellationToken ct = default)
    {
        if (!token.StartsWith(AgentSessionTools.TokenPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<AgentSessionTokenIdentity>(
            new CommandDefinition(FindSql, new { hash = StoreSecrets.Hash(token) }, cancellationToken: ct));
    }

    public async Task MarkContactedAsync(Guid sessionId, CancellationToken ct = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE agent_session SET agent_contacted_at = @now WHERE id = @sessionId AND agent_contacted_at IS NULL",
            new { sessionId, now = time.GetUtcNow() }, cancellationToken: ct));
    }
}
