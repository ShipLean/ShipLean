using Dapper;
using Npgsql;
using ShipLean.Contracts.Demos;

namespace ShipLean.WebApi.Tests.Demos;

// The Feature's real key and title and its project's key, nothing else: the run's tests are about who gets the link.
internal sealed class FeatureNamedDemoData(NpgsqlDataSource dataSource) : IFeatureDemoData
{
    public async Task<FeatureDemoData> ReadAsync(Guid featureId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleAsync<(string FeatureKey, string Title, string ProjectKey)>(new CommandDefinition(
            "SELECT w.key, w.title, p.key FROM work_item w JOIN project p ON p.id = w.project_id WHERE w.id = @featureId",
            new { featureId }, cancellationToken: cancellationToken));
        return new FeatureDemoData(
            new FeatureDemoFeature(row.FeatureKey, row.Title, string.Empty, new DateOnly(2100, 1, 1)),
            new SprintDemoProject(row.ProjectKey, "Project", null, null, string.Empty),
            [],
            new SprintDemoRetroData([], [], [], []),
            [],
            new FeatureDemoDelaySummary(0, 0, 0, 0),
            [],
            false);
    }
}
