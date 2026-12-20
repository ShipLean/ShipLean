using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Transports;

// A Cursor connection's cap on live sessions per project (CursorConnectionSettings.MaxLiveSessionsPerProject): implement and demo sessions of
// the connection on the project's items that hold a live slot count; design sessions are never checked and other connection types are never
// capped. Two Starts that read the count at the same moment can both pass it, so a project can overshoot the cap by one per concurrent start; that is accepted
// (the cap protects Cursor's workers, not a hard quota), and a start that meets the cap ends as AtCapacity with no retry (D7).
internal sealed class AgentStartLimits(NpgsqlDataSource dataSource) : IAgentStartLimits
{
    private const string CountLive =
        $"""
        SELECT count(*)
        FROM agent_session s JOIN work_item w ON w.id = s.work_item_id
        WHERE s.connection_id = @connectionId AND w.project_id = @projectId
          AND s.mode IN ('implement', 'demo') AND s.state IN {AgentSessionLiveStates.Sql}
        """;

    public async Task<AgentStartBlock?> CheckAsync(Guid projectId, AgentConnection connection, CancellationToken cancellationToken)
    {
        if (connection.Type != AgentConnectionTypes.CursorCloud || connection.Cursor is not { } settings)
        {
            return null;
        }

        await using var database = await dataSource.OpenConnectionAsync(cancellationToken);
        var live = await database.ExecuteScalarAsync<long>(new CommandDefinition(CountLive, new { connectionId = connection.Id, projectId }, cancellationToken: cancellationToken));
        return live >= settings.MaxLiveSessionsPerProject ? AgentStartBlock.AtCapacity : null;
    }
}
