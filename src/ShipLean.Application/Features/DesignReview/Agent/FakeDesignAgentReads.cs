using Dapper;
using Npgsql;
using ShipLean.Application.Features.DesignReview.Comments;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Agent;

// TODO: reads the design's session, its next batch and its batches; the agent lane replaces this. The rule that a project with no agent connection has no Agent
// section is real: the read answers null for it (D16).
public sealed class FakeDesignAgentReads(NpgsqlDataSource dataSource) : IDesignAgentReads
{
    private const string ConnectionSql =
        "SELECT (p.agent_connection_id IS NOT NULL AND c.archived_at IS NULL) FROM project p LEFT JOIN agent_connection c ON c.id = p.agent_connection_id WHERE p.id = @projectId";

    public static DesignBatchDto Batch { get; } = new(new Guid("5b0a0003-0000-4000-8000-000000000001"), 1, "Joel Dickson", "2h ago", DesignBatchState.Returned, null, 2, 3);

    public async Task<DesignAgentDto?> AgentAsync(Guid projectId, Guid featureId, string designName, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var connected = await connection.QuerySingleOrDefaultAsync<bool>(new CommandDefinition(ConnectionSql, new { projectId }, cancellationToken: cancellationToken));
        return connected
            ? new DesignAgentDto(
                DesignSessionState.Waiting, null,
                [new Guid("5b0a0001-0000-4000-8000-000000000002")], [new Guid("5b0a0002-0000-4000-8000-000000000001")],
                [Batch])
            : null;
    }
}
