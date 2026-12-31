using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;

namespace ShipLean.Application.Features.Demos.Feature.Reads;

// TODO: a stand-in until the Feature demo is read from feature_demo. It answers with the Feature, whether sprints are on and whether it is finished,
// and never with a run, a video, chapters or counts. The real reader takes its blocks from FeatureDemoEligibility over all the facts.
public sealed class FeatureDemoReader(IProjectAccess access, NpgsqlDataSource dataSource) : IFeatureDemoReader
{
    public async Task<FeatureDemoDto> GetAsync(Guid featureId, CancellationToken cancellationToken = default)
    {
        await access.RequireAsync(ProjectItem.WorkItem, featureId, ProjectRole.Member, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(
            """
            SELECT w.key, w.title, s.id AS stateId, s.name AS stateName, s.category, p.sprints_enabled AS sprintsEnabled
            FROM work_item w JOIN state s ON s.id = w.state_id JOIN project p ON p.id = w.project_id
            WHERE w.id = @featureId AND w.type = 'feature'
            """,
            new { featureId }, cancellationToken: cancellationToken)) ?? throw ApiException.NotFound("Feature not found.");

        var category = Enum.Parse<StateCategory>(row.Category, ignoreCase: true);
        var completed = category == StateCategory.Completed;
        var blocked = FeatureDemoEligibility.ForButton(new FeatureDemoEligibilityFacts(row.SprintsEnabled, completed, false, true, true, true));
        var band = completed
            ? new FeatureDemoBandDto($"Make a demo of {row.Title}.", "An agent starts a copy of the project with sample data, films what this Feature changed and uploads the video here.")
            : new FeatureDemoBandDto(FeatureDemoEligibility.NotFinishedMessage, "A demo is a short video of what the Feature changed.");
        return new FeatureDemoDto(
            row.Key,
            row.Title,
            new StateRef(row.StateId, row.StateName, category),
            !row.SprintsEnabled,
            completed ? FeatureDemoStatus.None : FeatureDemoStatus.NotFinished,
            band,
            null,
            null,
            [],
            null,
            new SprintDemoYouTubeDto(YouTubeDemoState.None, null, null, null, null),
            new FeatureDemoActionsDto(false, "Create demo", blocked?.Message, null, false),
            null,
            null,
            null,
            null,
            0,
            0,
            false,
            []);
    }

    private sealed record Row(string Key, string Title, Guid StateId, string StateName, string Category, bool SprintsEnabled);
}
