using Dapper;
using Npgsql;
using ShipLean.Application.Features.Demos.Data;
using ShipLean.Application.Features.Demos.Feature.Reads;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Views.Timeline;

namespace ShipLean.Application.Features.Demos.Feature.Data;

// What a finished Feature's demo needs to know (D19): one part for the Feature and for each Feature under it, built as the sprint demo
// builds them. Which Features, their order, the limit and which Feature a story is in are FeatureDemoCoveredRead's, so the video agrees
// with the page. It is also read when a waiting demo starts, so it never asks who the current user is.
public sealed class FeatureDemoDataReader(NpgsqlDataSource dataSource, IFeatureTimelineReads timelines, IFeatureDelays featureDelays, ITokenEstimates estimates) : IFeatureDemoData
{
    public async Task<FeatureDemoData> ReadAsync(Guid featureId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var truncation = new DemoParts.Truncation();

        var feature = await connection.QuerySingleAsync<FeatureDemoRow>(new CommandDefinition(FeatureDemoDataSql.Feature, new { featureId }, cancellationToken: cancellationToken));
        var projectId = feature.ProjectId;
        var project = await connection.QuerySingleAsync<SprintDemoProject>(new CommandDefinition(FeatureDemoDataSql.Project, new { projectId }, cancellationToken: cancellationToken));
        var covered = await FeatureDemoCoveredRead.ReadAsync(connection, feature, cancellationToken);

        (string Key, string Title)[] chapters = [(feature.Key, feature.Title), .. covered.Where(item => item.Type == WorkItemTypeId.Feature).Select(item => (item.Key, item.Title))];
        var closed = covered.Where(item => item.Type != WorkItemTypeId.Feature && item.State.Category == StateCategory.Completed).ToList();
        string[] keys = [.. chapters.Select(chapter => chapter.Key), .. closed.Select(item => item.Key)];
        var ids = (await connection.QueryAsync<IdRow>(new CommandDefinition(FeatureDemoDataSql.ItemIds, new { projectId, keys }, cancellationToken: cancellationToken)))
            .ToDictionary(row => row.Key, row => row.Id, StringComparer.Ordinal);

        var listed = chapters.Select(chapter => ids[chapter.Key]).ToList();
        var partIds = listed.Take(FeatureDemoCoverage.MaxFeatures).ToArray();
        FeatureDemoOmittedFeature[] omitted = [.. chapters.Skip(FeatureDemoCoverage.MaxFeatures).Select(chapter => new FeatureDemoOmittedFeature(chapter.Key, chapter.Title))];

        var featureRows = (await connection.QueryAsync<DemoParts.FeatureRow>(new CommandDefinition(SprintDemoDataSql.Features, new { featureIds = partIds }, cancellationToken: cancellationToken)))
            .OrderBy(row => Array.IndexOf(partIds, row.Id)).ToList();
        var stories = await StoriesAsync(connection, closed, ids, partIds, cancellationToken);

        var points = (await connection.QueryAsync<TreePointRow>(new CommandDefinition(
            FeatureDemoDataSql.RetroPoints, new { projectId, roots = new[] { featureId }, textLength = SprintDemoDataReader.MaxPointTextLength }, cancellationToken: cancellationToken))).ToList();
        var actions = (await connection.QueryAsync<SprintDemoActionLine>(new CommandDefinition(
            FeatureDemoDataSql.Actions, new { projectId, featureId, partIds, pointIds = points.Select(point => point.PointId).ToArray() }, cancellationToken: cancellationToken))).ToList();
        var placed = points.Select(point => new DemoParts.PointRow(PartOf(point, featureId, listed, partIds), point.Category, point.Text, point.Theme)).ToList();

        var read = await DemoParts.ReadAsync(
            new DemoParts.DemoPartSources(timelines, featureDelays, estimates), connection,
            new DemoParts.DemoPartRequest(projectId, project.Key, featureRows, stories, placed, FeatureDemoDataSql.DelayCauses, new { projectId, partIds }),
            truncation, cancellationToken);

        var delays = read.Parts.SelectMany(part => part.Delays).ToList();
        var summary = new FeatureDemoDelaySummary(
            delays.Count,
            delays.Count(delay => delay is { Cause: not null, ProposedChange: not null }),
            DemoParts.Hours(read.Delays.Sum(part => part.WaitingHours)),
            DemoParts.Hours(read.Delays.Sum(part => part.BuildHours)));
        var retro = DemoParts.Retro(placed.Where(point => point.FeatureId is null).ToList(), truncation, int.MaxValue);
        truncation.Mark(omitted.Length > 0);

        return FeatureDemoDataBudget.Apply(new FeatureDemoData(
            new FeatureDemoFeature(feature.Key, feature.Title, $"/p/{project.Key}/items/{feature.Key}", DateOnly.FromDateTime(feature.StateChangedAt.UtcDateTime)),
            project,
            read.Parts,
            retro,
            actions,
            summary,
            omitted,
            truncation.Happened));
    }

    // The closed stories and bugs of the parts, in the page's order, each placed in the part the page puts it in.
    private static async Task<List<DemoParts.StoryRow>> StoriesAsync(
        NpgsqlConnection connection, IReadOnlyList<FeatureDemoCoveredDto> closed, Dictionary<string, Guid> ids, Guid[] partIds, CancellationToken cancellationToken)
    {
        var placed = closed.Where(item => partIds.Contains(ids[item.FeatureKey])).ToList();
        var storyIds = placed.Select(item => ids[item.Key]).ToArray();
        var rows = (await connection.QueryAsync<DemoParts.StoryRow>(new CommandDefinition(
            FeatureDemoDataSql.Stories, new { storyIds, summaryLength = SprintDemoDataReader.MaxSummaryLength }, cancellationToken: cancellationToken)))
            .ToDictionary(row => row.Id);
        return [.. placed.Select(item => rows[ids[item.Key]] with { FeatureId = ids[item.FeatureKey] })];
    }

    // The part a retro point counts for, or null when it is in none: a Feature's own retro, or a story's or bug's, placed as the page
    // places the story (one whose Feature is Removed is with the demo's own). A task's retro and one of an omitted Feature are in none.
    private static Guid? PartOf(TreePointRow point, Guid featureId, List<Guid> listed, Guid[] partIds)
    {
        Guid? under = point.Type switch
        {
            "feature" => point.ItemId,
            "story" or "bug" => point.ParentId is { } parent && listed.Contains(parent) ? parent : featureId,
            _ => null,
        };
        return under is { } id && partIds.Contains(id) ? id : null;
    }

    private sealed record IdRow(Guid Id, string Key);

    private sealed record TreePointRow(Guid ItemId, string Type, Guid? ParentId, Guid PointId, string Category, string Text, string? Theme);
}
