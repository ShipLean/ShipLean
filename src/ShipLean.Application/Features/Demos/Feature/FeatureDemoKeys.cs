using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Feature;

// The demo routes' item key to the Feature's id: member access first, then the key must name a Feature of the project.
public sealed class FeatureDemoKeys(IProjectAccess access, NpgsqlDataSource dataSource) : IFeatureDemoKeys
{
    public async Task<Guid> RequireAsync(Guid projectId, string itemKey, CancellationToken cancellationToken = default)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT id FROM work_item WHERE project_id = @projectId AND key = upper(@itemKey) AND type = 'feature'",
            new { projectId, itemKey }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("Feature not found.");
    }
}
