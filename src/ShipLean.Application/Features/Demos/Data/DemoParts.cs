using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Application.Plans;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Views.Timeline;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Application.WorkItems.Estimates;

namespace ShipLean.Application.Features.Demos.Data;

// One part per Feature (why, measure, stories, plan, reviews, pull requests, timing, delays), as the sprint demo and the Feature demo
// both film it. The caller says which Features, stories and retro points, and where the causes of delay come from. The limits are
// SprintDemoDataReader's. The number of its own queries doesn't grow with the Features; the timelines and the delays do.
internal static class DemoParts
{
    private static readonly string[] Categories = ["wentWell", "wentBadly", "improve", "notInPlan"];

    // Call with the connection open. It is released for the estimates, the timelines and the delays, which each take one of their own;
    // Dapper opens it again for the few reads after them.
    public static async Task<DemoPartsRead> ReadAsync(
        DemoPartSources sources, NpgsqlConnection connection, DemoPartRequest request, Truncation truncation, CancellationToken cancellationToken)
    {
        var featureRows = request.Features;
        var featureIds = featureRows.Select(row => row.Id).ToArray();
        var storyIds = request.Stories.Select(story => story.Id).ToArray();
        var tasks = (await connection.QueryAsync<TaskRow>(new CommandDefinition(SprintDemoDataSql.Tasks, new { storyIds }, cancellationToken: cancellationToken))).ToLookup(task => task.StoryId);
        var plan = (await connection.QueryAsync<PlanRow>(new CommandDefinition(SprintDemoDataSql.PlanShape, new { featureIds }, cancellationToken: cancellationToken))).ToList();
        var reviews = (await connection.QueryAsync<ReviewRow>(new CommandDefinition(
            SprintDemoDataSql.PlanReviews, new { featureIds, reviewPrefix = PlanMarkers.ReviewPrefix + "%" }, cancellationToken: cancellationToken))).ToDictionary(row => row.FeatureId, row => row.Rounds);
        var pullRequests = (await connection.QueryAsync<PullRequestRow>(new CommandDefinition(
            SprintDemoDataSql.PullRequests, new { featureIds, pullRequestPrefix = PlanMarkers.PullRequestPrefix + "%" }, cancellationToken: cancellationToken))).ToLookup(row => row.FeatureId, row => row.Url);
        var attachments = (await connection.QueryAsync<AttachmentRow>(new CommandDefinition(SprintDemoDataSql.Attachments, new { featureIds }, cancellationToken: cancellationToken))).ToLookup(row => row.FeatureId, row => row.Name);

        await connection.CloseAsync();
        var tokens = await sources.Estimates.ForAsync(request.ProjectId, storyIds, cancellationToken);

        // SHIP-2330: the plan's timing comes from each planned Feature's timeline, read in UTC with no viewer.
        var timings = new Dictionary<Guid, FeatureTimelineViewDto>();
        foreach (var featureId in featureIds.Where(id => plan.Any(member => member.FeatureId == id && member.Kind == "story")))
        {
            timings[featureId] = await sources.Timelines.ReadUtcAsync(request.ProjectId, featureId, cancellationToken);
        }

        var delays = await sources.Delays.ForFeaturesAsync(request.ProjectId, featureIds, cancellationToken);
        var delayLines = await DelaysAsync(connection, request, delays, truncation, cancellationToken);

        var parts = featureRows.Select(row => Feature(
            row, request.ProjectKey, request.Stories.Where(story => story.FeatureId == row.Id).ToList(), tasks, tokens, plan.Where(member => member.FeatureId == row.Id).ToList(),
            reviews.GetValueOrDefault(row.Id), timings.GetValueOrDefault(row.Id), [.. pullRequests[row.Id].Distinct()], [.. attachments[row.Id]],
            request.Points.Where(point => point.FeatureId == row.Id).ToList(), truncation) with
        { Delays = [.. delayLines[row.Id]] }).ToList();
        return new DemoPartsRead(parts, delays, tasks, tokens);
    }

    // Each Feature's big delays, with the cause an analysis gave the same Feature and kind.
    private static async Task<ILookup<Guid, SprintDemoDelay>> DelaysAsync(
        NpgsqlConnection connection, DemoPartRequest request, IReadOnlyList<FeatureDelays> delays, Truncation truncation, CancellationToken cancellationToken)
    {
        var all = delays.SelectMany(feature => feature.Delays).ToList();
        var causes = (await connection.QueryAsync<CauseRow>(new CommandDefinition(request.CausesSql, request.CausesArgs, cancellationToken: cancellationToken)))
            .ToDictionary(row => (row.FeatureId, Enum.Parse<FeatureDelayKind>(row.Kind, ignoreCase: true)));
        var keys = all.SelectMany(delay => delay.Waits.Take(SprintDemoDataReader.MaxEvidenceLines)).Where(wait => wait.PullRequestUrl is null).SelectMany(wait => wait.ItemKeys).Distinct().ToArray();
        var titles = (await connection.QueryAsync<TitleRow>(new CommandDefinition(SprintDemoDataSql.ItemTitles, new { projectId = request.ProjectId, keys }, cancellationToken: cancellationToken)))
            .ToDictionary(row => row.Key, row => row.Title, StringComparer.Ordinal);

        return all.ToLookup(delay => delay.FeatureId, delay =>
        {
            var cause = causes.GetValueOrDefault((delay.FeatureId, delay.Kind));
            return new SprintDemoDelay(
                delay.Kind, delay.Hours, delay.Label, delay.ShareOfBuild,
                [.. delay.Waits.Take(SprintDemoDataReader.MaxEvidenceLines).Select(wait => Evidence(wait, titles, truncation))],
                Cut(cause?.Cause, SprintDemoDataReader.MaxDelayTextLength, truncation),
                Cut(cause?.ProposedChange, SprintDemoDataReader.MaxDelayTextLength, truncation),
                cause?.ActionKey);
        });
    }

    // One line: the pull request's address, or else the titles of the items that waited, and how long.
    private static string Evidence(FeatureDelayWait wait, Dictionary<string, string> titles, Truncation truncation)
    {
        var subject = wait.PullRequestUrl ?? string.Join(", ", wait.ItemKeys.Select(key => titles[key]));
        return $"{Cut(subject, SprintDemoDataReader.MaxEvidenceSubjectLength, truncation)} waited {wait.Label}";
    }

    public static double Hours(double sum) => Math.Round(sum, 1, MidpointRounding.AwayFromZero);

    public static string? Cut(string? text, int length, Truncation truncation)
    {
        var trimmed = text?.Trim();
        if (trimmed is null || trimmed.Length <= length)
        {
            return trimmed;
        }
        truncation.Mark(true);
        return trimmed[..length];
    }

    private static SprintDemoFeatureData Feature(
        FeatureRow row, string projectKey, List<StoryRow> stories, ILookup<Guid, TaskRow> tasks, IReadOnlyDictionary<Guid, TokenEstimateDto>? tokens, List<PlanRow> members, int reviewRounds,
        FeatureTimelineViewDto? timeline, IReadOnlyList<string> pullRequests, IReadOnlyList<string> attachmentNames, List<PointRow> points, Truncation truncation)
    {
        var parts = DemoWhy.Extract(row.Description, row.MeasureJson);
        var why = parts.Why;
        if (why is not null && why.Length > SprintDemoDataReader.MaxWhyLength)
        {
            why = why[..SprintDemoDataReader.MaxWhyLength];
            truncation.Mark(true);
        }
        truncation.Mark(stories.Count > SprintDemoDataReader.MaxStoriesPerFeature);
        return new SprintDemoFeatureData(
            row.Key, row.Title, row.State, $"/p/{projectKey}/items/{row.Key}", row.Goal, why, parts.Measure,
            [.. stories.Take(SprintDemoDataReader.MaxStoriesPerFeature).Select(story => Story(story, tasks, tokens, truncation))],
            PlanFacts(members, reviewRounds, pullRequests, timeline, truncation),
            Retro(points, truncation, SprintDemoDataReader.MaxRetroPointsPerFeature),
            attachmentNames,
            pullRequests,
            Math.Max(0, stories.Count - SprintDemoDataReader.MaxStoriesPerFeature));
    }

    // A plan is the Feature's live stories. Its waves are the distinct wave: tags; a story without one is a wave of its own, as PlanReads reads it.
    // Timing (SHIP-2330) times those waves on the Feature's timeline.
    private static SprintDemoPlanFacts? PlanFacts(
        List<PlanRow> members, int reviewRounds, IReadOnlyList<string> pullRequests, FeatureTimelineViewDto? timeline, Truncation truncation)
    {
        var planStories = members.Where(member => member.Kind == "story").Select(member => (member.Key, PlanTags.Parse((string[])member.Tags).Wave)).ToList();
        if (planStories.Count == 0)
        {
            return null;
        }
        var waves = planStories.Select(story => story.Wave).OfType<WaveLabel>().Select(wave => wave.Text).Distinct().Count() + planStories.Count(story => story.Wave is null);
        SprintDemoTiming? timing = null;
        if (timeline is not null)
        {
            (timing, var cut) = DemoTiming.Build(timeline, planStories);
            truncation.Mark(cut);
        }
        return new SprintDemoPlanFacts(waves, planStories.Count, members.Count(member => member.Kind == "task"), reviewRounds, pullRequests, timing);
    }

    public static SprintDemoStoryLine Story(
        StoryRow row, ILookup<Guid, TaskRow> tasks, IReadOnlyDictionary<Guid, TokenEstimateDto>? tokens, Truncation truncation)
    {
        var summary = string.IsNullOrWhiteSpace(row.Summary) ? null : row.Summary.Trim();
        if (summary is not null && summary.Length > SprintDemoDataReader.MaxSummaryLength)
        {
            summary = summary[..SprintDemoDataReader.MaxSummaryLength];
            truncation.Mark(true);
        }
        var criteria = (JsonSerializer.Deserialize<List<ChecklistItem>>(row.Criteria, PersistedJson.Options) ?? [])
            .Select(item => item.Text.Trim()).Where(text => text.Length > 0).ToList();
        truncation.Mark(criteria.Count > SprintDemoDataReader.MaxCriteria);
        var taskLines = tasks[row.Id].ToList();
        truncation.Mark(taskLines.Count > SprintDemoDataReader.MaxTasksPerStory);
        return new SprintDemoStoryLine(
            row.Key, row.Type, row.Title, row.State, tokens is null ? row.Points : null, summary,
            [.. criteria.Take(SprintDemoDataReader.MaxCriteria)],
            [.. taskLines.Take(SprintDemoDataReader.MaxTasksPerStory).Select(task => new SprintDemoTaskLine(task.Title, task.State))],
            tokens is null ? null : TokenLabel.Of(tokens[row.Id]));
    }

    public static SprintDemoRetroData Retro(List<PointRow> points, Truncation truncation, int limit = SprintDemoDataReader.MaxRetroPointsPerFeature)
    {
        truncation.Mark(points.Count > limit);
        var kept = points.Take(limit).ToList();
        IReadOnlyList<SprintDemoRetroPoint> Of(string category) => [.. kept.Where(point => point.Category == category).Select(point => Point(point, truncation))];
        return new SprintDemoRetroData(Of(Categories[0]), Of(Categories[1]), Of(Categories[2]), Of(Categories[3]));
    }

    private static SprintDemoRetroPoint Point(PointRow row, Truncation truncation)
    {
        var text = row.Text;
        if (text.Length > SprintDemoDataReader.MaxPointTextLength)
        {
            text = text[..SprintDemoDataReader.MaxPointTextLength];
            truncation.Mark(true);
        }
        return new SprintDemoRetroPoint(row.Theme, text);
    }

    public sealed class Truncation
    {
        public bool Happened { get; private set; }

        public void Mark(bool cut) => Happened |= cut;
    }

    public sealed record DemoPartSources(IFeatureTimelineReads Timelines, IFeatureDelays Delays, ITokenEstimates Estimates);

    // Features in chapter order. A story's FeatureId says which part it is in, and so does a point's.
    public sealed record DemoPartRequest(
        Guid ProjectId, string ProjectKey, IReadOnlyList<FeatureRow> Features, IReadOnlyList<StoryRow> Stories, IReadOnlyList<PointRow> Points,
        string CausesSql, object CausesArgs);

    public sealed record DemoPartsRead(
        List<SprintDemoFeatureData> Parts, IReadOnlyList<FeatureDelays> Delays, ILookup<Guid, TaskRow> Tasks, IReadOnlyDictionary<Guid, TokenEstimateDto>? Tokens);

    public sealed record FeatureRow(Guid Id, string Key, string Title, string State, string Goal, string Description, string? MeasureJson);

    public sealed record StoryRow(Guid Id, Guid? FeatureId, string Key, string Type, string Title, string State, decimal? Points, string Summary, string Criteria);

    public sealed record TaskRow(Guid StoryId, string Title, string State);

    public sealed record PointRow(Guid? FeatureId, string Category, string Text, string? Theme);

    public sealed record PlanRow(Guid FeatureId, string Kind, Array Tags, string Key);

    private sealed record ReviewRow(Guid FeatureId, int Rounds);

    private sealed record PullRequestRow(Guid FeatureId, string Url);

    private sealed record AttachmentRow(Guid FeatureId, string Name);

    private sealed record CauseRow(Guid FeatureId, string Kind, string? Cause, string? ProposedChange, string? ActionKey);

    private sealed record TitleRow(string Key, string Title);
}
