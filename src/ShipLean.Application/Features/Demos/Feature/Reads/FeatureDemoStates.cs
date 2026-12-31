using Dapper;
using Npgsql;
using ShipLean.Application.Features.Demos.Reads;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Sprints;

namespace ShipLean.Application.Features.Demos.Feature.Reads;

// Status-only reads over the same rows and rule as FeatureDemoReader, without opening the video, script and chapters files.
public sealed class FeatureDemoStates(IProjectAccess access, NpgsqlDataSource dataSource, ISprintsGate sprints, TimeProvider time) : IFeatureDemoStates
{
    private const string Finished = "w.project_id = @projectId AND w.type = 'feature' AND st.category = 'completed' AND (NOT @withoutDemo OR v.id IS NULL)";

    public async Task<FeatureDemoStatus> StatusAsync(Guid featureId, CancellationToken cancellationToken = default)
    {
        var (projectId, _) = await access.RequireAsync(ProjectItem.WorkItem, featureId, ProjectRole.Member, cancellationToken);
        var sprintsEnabled = await sprints.IsEnabledAsync(projectId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<FeatureDemoRow>(new CommandDefinition(
            $"SELECT {FeatureDemoRow.Columns} {FeatureDemoRow.From} WHERE w.id = @featureId AND w.type = 'feature'",
            new { featureId }, cancellationToken: cancellationToken)) ?? throw ApiException.NotFound("Feature not found.");
        return await StatusOfAsync(connection, row, sprintsEnabled, cancellationToken);
    }

    public async Task<FeatureDemoListDto> FinishedAsync(Guid projectId, bool withoutDemo, int limit, CancellationToken cancellationToken = default)
    {
        await access.RequireAsync(projectId, ProjectRole.Member, cancellationToken);
        var sprintsEnabled = await sprints.IsEnabledAsync(projectId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var total = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT count(*)::int {FeatureDemoRow.From} WHERE {Finished}", new { projectId, withoutDemo }, cancellationToken: cancellationToken));
        var found = (await connection.QueryAsync<FeatureDemoRow>(new CommandDefinition(
            $"SELECT {FeatureDemoRow.Columns} {FeatureDemoRow.From} WHERE {Finished} ORDER BY w.state_changed_at DESC, w.number DESC LIMIT @limit",
            new { projectId, withoutDemo, limit }, cancellationToken: cancellationToken))).ToList();

        var rows = new List<FeatureDemoListRowDto>(found.Count);
        foreach (var row in found)
        {
            rows.Add(new FeatureDemoListRowDto(
                row.Key,
                row.Title,
                row.StateChangedAt,
                await StatusOfAsync(connection, row, sprintsEnabled, cancellationToken),
                // With sprints on, a waiting request will not start, so it isn't waiting for anything.
                row.WaitsForAnalysis && !sprintsEnabled,
                row.HasVideo ? SprintDemoLabels.Duration(row.DurationSeconds ?? 0m) : null,
                PageUrl(row.ProjectKey, row.Key)));
        }

        return new FeatureDemoListDto(total, rows);
    }

    public async Task<IReadOnlyDictionary<Guid, FeatureDemoLinkDto>> LinksAsync(IReadOnlyCollection<Guid> featureIds, CancellationToken cancellationToken = default)
    {
        if (featureIds.Count == 0)
        {
            return new Dictionary<Guid, FeatureDemoLinkDto>();
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var found = await connection.QueryAsync<FeatureDemoRow>(new CommandDefinition(
            $"SELECT {FeatureDemoRow.Columns} {FeatureDemoRow.From} WHERE w.id = ANY(@ids) AND w.type = 'feature' AND v.id IS NOT NULL",
            new { ids = featureIds.ToArray() }, cancellationToken: cancellationToken));
        return found.ToDictionary(
            row => row.Id, row => new FeatureDemoLinkDto(PageUrl(row.ProjectKey, row.Key), SprintDemoLabels.Duration(row.DurationSeconds ?? 0m)));
    }

    private static string PageUrl(string projectKey, string key) => $"/p/{projectKey}/items/{key}/demo";

    private async Task<FeatureDemoStatus> StatusOfAsync(NpgsqlConnection connection, FeatureDemoRow row, bool sprintsEnabled, CancellationToken cancellationToken)
    {
        var session = row.DemoWorkItemId is { } itemId ? await SprintDemoLatestSession.ReadAsync(connection, itemId, cancellationToken) : null;
        return FeatureDemoStatusRule.Decide(row, session, sprintsEnabled, time.GetUtcNow());
    }
}
