using System.Globalization;
using Dapper;
using Npgsql;
using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts.Backlog;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Views.Timeline;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.Demos.Data;

// K7: what a sprint demo needs to know, per Feature, so the agent needn't call get_work_item. The SQL is SprintDemoDataSql's and
// SprintDemoEarlierResults's, and reads no failure log, root cause, comment body or author. Anything cut to a limit sets Truncated.
public sealed class SprintDemoDataReader(NpgsqlDataSource dataSource, ISprintFeatureReads backlog, IFeatureTimelineReads timelines, IFeatureDelays featureDelays, ITokenEstimates estimates) : ISprintDemoData
{
    internal const int MaxWhyLength = 4096;
    internal const int MaxStoriesPerFeature = 50;
    internal const int MaxSummaryLength = 600;
    internal const int MaxCriteria = 10;
    internal const int MaxTasksPerStory = 30;
    internal const int MaxRetroPointsPerFeature = 40;
    internal const int MaxPointTextLength = 400;
    internal const int MaxEvidenceLines = 3;
    internal const int MaxEvidenceSubjectLength = 200;
    internal const int MaxDelayTextLength = 600;

    private static readonly string[] StoryTypes = ["story", "bug"];

    public async Task<SprintDemoData> ReadAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var featureIds = (await backlog.FeaturesAsync(sprintId, cancellationToken)).Select(feature => feature.Id).ToArray();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var truncation = new DemoParts.Truncation();

        var head = await connection.QuerySingleAsync<HeadRow>(new CommandDefinition(SprintDemoDataSql.SprintAndProject, new { sprintId }, cancellationToken: cancellationToken));
        var featureRows = (await connection.QueryAsync<DemoParts.FeatureRow>(new CommandDefinition(SprintDemoDataSql.Features, new { featureIds }, cancellationToken: cancellationToken))).ToList();
        var stories = (await connection.QueryAsync<DemoParts.StoryRow>(new CommandDefinition(
            SprintDemoDataSql.Stories, new { sprintId, types = StoryTypes, summaryLength = MaxSummaryLength }, cancellationToken: cancellationToken))).ToList();
        var points = (await connection.QueryAsync<DemoParts.PointRow>(new CommandDefinition(
            SprintDemoDataSql.RetroPoints, new { sprintId, textLength = MaxPointTextLength }, cancellationToken: cancellationToken))).ToList();
        var actions = await connection.QueryAsync<ActionRow>(new CommandDefinition(SprintDemoDataSql.Actions, new { sprintId }, cancellationToken: cancellationToken));
        var (earlierResults, earlierResultsCut) = await SprintDemoEarlierResults.ReadAsync(connection, sprintId, cancellationToken);
        truncation.Mark(earlierResultsCut);

        var read = await DemoParts.ReadAsync(
            new DemoParts.DemoPartSources(timelines, featureDelays, estimates), connection,
            new DemoParts.DemoPartRequest(head.ProjectId, head.ProjectKey, featureRows, stories, points, SprintDemoDataSql.DelayCauses, new { sprintId }),
            truncation, cancellationToken);
        var features = read.Parts;
        var delays = read.Delays;

        var shown = featureRows.Select(row => row.Id).ToHashSet();
        var otherWork = stories.Where(story => story.FeatureId is null).Select(story => DemoParts.Story(story, read.Tasks, read.Tokens, truncation)).ToList();

        var allDelays = features.SelectMany(feature => feature.Delays).ToList();
        var summary = new SprintDemoDelaySummary(
            allDelays.Count,
            allDelays.Count(delay => delay is { Cause: not null, ProposedChange: not null }),
            DemoParts.Hours(delays.Sum(feature => feature.WaitingHours)),
            DemoParts.Hours(delays.Sum(feature => feature.BuildHours)),
            await EarlierSprintAsync(connection, head.ProjectId, sprintId, cancellationToken));

        return SprintDemoDataBudget.Apply(new SprintDemoData(
            new SprintDemoSprint(head.SprintName, head.SprintGoal, DateOnly.ParseExact(head.StartDate, "yyyy-MM-dd", CultureInfo.InvariantCulture), DateOnly.ParseExact(head.EndDate, "yyyy-MM-dd", CultureInfo.InvariantCulture), head.Closed),
            new SprintDemoProject(head.ProjectKey, head.ProjectName, head.RepoUrl, head.BaseBranch, head.Environment),
            features,
            otherWork,
            DemoParts.Retro(points.Where(point => point.FeatureId is null || !shown.Contains(point.FeatureId.Value)).ToList(), truncation, int.MaxValue),
            [.. actions.Select(action => new SprintDemoActionLine(action.Key, action.Title, action.State))],
            truncation.Happened)
        { DelaySummary = summary, EarlierResults = earlierResults });
    }

    private async Task<SprintDemoDelaySummary.EarlierSprint?> EarlierSprintAsync(NpgsqlConnection connection, Guid projectId, Guid sprintId, CancellationToken cancellationToken)
    {
        var earlier = await connection.QuerySingleOrDefaultAsync<EarlierRow>(new CommandDefinition(SprintDemoDataSql.EarlierSprintDelays, new { sprintId }, cancellationToken: cancellationToken));
        if (earlier is null)
        {
            return null;
        }
        var delays = await featureDelays.ForSprintAsync(projectId, earlier.SprintId, cancellationToken);
        return new SprintDemoDelaySummary.EarlierSprint(
            earlier.Name, earlier.Total, earlier.Explained, DemoParts.Hours(delays.Sum(feature => feature.WaitingHours)), DemoParts.Hours(delays.Sum(feature => feature.BuildHours)));
    }

    private sealed record HeadRow(string SprintName, string SprintGoal, string StartDate, string EndDate, bool Closed, string ProjectKey, string ProjectName, string? RepoUrl, string? BaseBranch, string Environment, Guid ProjectId);

    private sealed record ActionRow(string Key, string Title, string State);

    private sealed record EarlierRow(Guid SprintId, string Name, int Total, int Explained);
}
