using Dapper;
using Npgsql;

namespace ShipLean.Application.WorkItems.Estimates;

// Every Feature's parent in a project, Removed and Triage ones included: they are in no list or group, but the Features under
// them still sit under the one above, so a total over nested Features (TokenTotals) has to walk through them. Opens its own
// connection: call it with none open.
public static class FeatureParents
{
    public static async Task<Dictionary<Guid, Guid>> ReadAsync(NpgsqlDataSource dataSource, Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<(Guid Id, Guid ParentId)>(new CommandDefinition(
            "SELECT id, parent_id FROM work_item WHERE project_id = @projectId AND type = 'feature' AND parent_id IS NOT NULL",
            new { projectId }, cancellationToken: cancellationToken));
        return rows.ToDictionary(r => r.Id, r => r.ParentId);
    }
}
