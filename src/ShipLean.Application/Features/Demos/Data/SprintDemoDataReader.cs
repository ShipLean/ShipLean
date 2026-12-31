using System.Globalization;
using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Application.Plans;
using ShipLean.Application.WorkItems.Estimates;
using ShipLean.Contracts.Backlog;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Persisted;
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
    private static readonly string[] Categories = ["wentWell", "wentBadly", "improve", "notInPlan"];

    public async Task<SprintDemoData> ReadAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var featureIds = (await backlog.FeaturesAsync(sprintId, cancellationToken)).Select(feature => feature.Id).ToArray();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var truncation = new Truncation();

        var head = await connection.QuerySingleAsync<HeadRow>(new CommandDefinition(SprintDemoDataSql.SprintAndProject, new { sprintId }, cancellationToken: cancellationToken));
        var featureRows = (await connection.QueryAsync<FeatureRow>(new CommandDefinition(SprintDemoDataSql.Features, new { featureIds }, cancellationToken: cancellationToken))).ToList();
        var stories = (await connection.QueryAsync<StoryRow>(new CommandDefinition(
            SprintDemoDataSql.Stories, new { sprintId, types = StoryTypes, summaryLength = MaxSummaryLength }, cancellationToken: cancellationToken))).ToList();
        var storyIds = stories.Select(story => story.Id).ToArray();
        var tasks = (await connection.QueryAsync<TaskRow>(new CommandDefinition(SprintDemoDataSql.Tasks, new { storyIds }, cancellationToken: cancellationToken))).ToLookup(task => task.StoryId);
        var plan = (await connection.QueryAsync<PlanRow>(new CommandDefinition(SprintDemoDataSql.PlanShape, new { featureIds }, cancellationToken: cancellationToken))).ToList();
        var reviews = (await connection.QueryAsync<ReviewRow>(new CommandDefinition(
            SprintDemoDataSql.PlanReviews, new { featureIds, reviewPrefix = PlanMarkers.ReviewPrefix + "%" }, cancellationToken: cancellationToken))).ToDictionary(row => row.FeatureId, row => row.Rounds);
        var pullRequests = (await connection.QueryAsync<PullRequestRow>(new CommandDefinition(
            SprintDemoDataSql.PullRequests, new { featureIds, pullRequestPrefix = PlanMarkers.PullRequestPrefix + "%" }, cancellationToken: cancellationToken))).ToLookup(row => row.FeatureId, row => row.Url);
        var attachments = (await connection.QueryAsync<AttachmentRow>(new CommandDefinition(SprintDemoDataSql.Attachments, new { featureIds }, cancellationToken: cancellationToken))).ToLookup(row => row.FeatureId, row => row.Name);
        var points = (await connection.QueryAsync<PointRow>(new CommandDefinition(
            SprintDemoDataSql.RetroPoints, new { sprintId, textLength = MaxPointTextLength }, cancellationToken: cancellationToken))).ToList();
        var actions = await connection.QueryAsync<ActionRow>(new CommandDefinition(SprintDemoDataSql.Actions, new { sprintId }, cancellationToken: cancellationToken));
        var (earlierResults, earlierResultsCut) = await SprintDemoEarlierResults.ReadAsync(connection, sprintId, cancellationToken);
        truncation.Mark(earlierResultsCut);

        // Released first: the estimates, the timelines and the delays each take a connection of their own. Dapper opens this one again
        // for the few reads after them.
        await connection.CloseAsync();
        var tokens = await estimates.ForAsync(head.ProjectId, storyIds, cancellationToken);

        // SHIP-2330: the plan's timing comes from each planned Feature's timeline, read in UTC with no viewer.
        var timings = new Dictionary<Guid, FeatureTimelineViewDto>();
        foreach (var featureId in featureRows.Select(row => row.Id).Where(id => plan.Any(member => member.FeatureId == id && member.Kind == "story")))
        {
            timings[featureId] = await timelines.ReadUtcAsync(head.ProjectId, featureId, cancellationToken);
        }

        var delays = await featureDelays.ForFeaturesAsync(head.ProjectId, [.. featureRows.Select(row => row.Id)], cancellationToken);
        var delayLines = await DelaysAsync(connection, head.ProjectId, sprintId, delays, truncation, cancellationToken);

        var shown = featureRows.Select(row => row.Id).ToHashSet();
        var features = featureRows.Select(row => Feature(
            row, head.ProjectKey, stories.Where(story => story.FeatureId == row.Id).ToList(), tasks, tokens, plan.Where(member => member.FeatureId == row.Id).ToList(),
            reviews.GetValueOrDefault(row.Id), timings.GetValueOrDefault(row.Id), [.. pullRequests[row.Id].Distinct()], [.. attachments[row.Id]],
            points.Where(point => point.FeatureId == row.Id).ToList(), truncation) with
        { Delays = [.. delayLines[row.Id]] }).ToList();
        var otherWork = stories.Where(story => story.FeatureId is null).Select(story => Story(story, tasks, tokens, truncation)).ToList();

        var allDelays = features.SelectMany(feature => feature.Delays).ToList();
        var summary = new SprintDemoDelaySummary(
            allDelays.Count,
            allDelays.Count(delay => delay is { Cause: not null, ProposedChange: not null }),
            Hours(delays.Sum(feature => feature.WaitingHours)),
            Hours(delays.Sum(feature => feature.BuildHours)),
            await EarlierSprintAsync(connection, head.ProjectId, sprintId, cancellationToken));

        return SprintDemoDataBudget.Apply(new SprintDemoData(
            new SprintDemoSprint(head.SprintName, head.SprintGoal, DateOnly.ParseExact(head.StartDate, "yyyy-MM-dd", CultureInfo.InvariantCulture), DateOnly.ParseExact(head.EndDate, "yyyy-MM-dd", CultureInfo.InvariantCulture), head.Closed),
            new SprintDemoProject(head.ProjectKey, head.ProjectName, head.RepoUrl, head.BaseBranch, head.Environment),
            features,
            otherWork,
            Retro(points.Where(point => point.FeatureId is null || !shown.Contains(point.FeatureId.Value)).ToList(), truncation, int.MaxValue),
            [.. actions.Select(action => new SprintDemoActionLine(action.Key, action.Title, action.State))],
            truncation.Happened)
        { DelaySummary = summary, EarlierResults = earlierResults });
    }

    // Each Feature's big delays, with the cause the sprint's analysis gave the same Feature and kind.
    private static async Task<ILookup<Guid, SprintDemoDelay>> DelaysAsync(
        NpgsqlConnection connection, Guid projectId, Guid sprintId, IReadOnlyList<FeatureDelays> delays, Truncation truncation, CancellationToken cancellationToken)
    {
        var all = delays.SelectMany(feature => feature.Delays).ToList();
        var causes = (await connection.QueryAsync<CauseRow>(new CommandDefinition(SprintDemoDataSql.DelayCauses, new { sprintId }, cancellationToken: cancellationToken)))
            .ToDictionary(row => (row.FeatureId, Enum.Parse<FeatureDelayKind>(row.Kind, ignoreCase: true)));
        var keys = all.SelectMany(delay => delay.Waits.Take(MaxEvidenceLines)).Where(wait => wait.PullRequestUrl is null).SelectMany(wait => wait.ItemKeys).Distinct().ToArray();
        var titles = (await connection.QueryAsync<TitleRow>(new CommandDefinition(SprintDemoDataSql.ItemTitles, new { projectId, keys }, cancellationToken: cancellationToken)))
            .ToDictionary(row => row.Key, row => row.Title, StringComparer.Ordinal);

        return all.ToLookup(delay => delay.FeatureId, delay =>
        {
            var cause = causes.GetValueOrDefault((delay.FeatureId, delay.Kind));
            return new SprintDemoDelay(
                delay.Kind, delay.Hours, delay.Label, delay.ShareOfBuild,
                [.. delay.Waits.Take(MaxEvidenceLines).Select(wait => Evidence(wait, titles, truncation))],
                Cut(cause?.Cause, MaxDelayTextLength, truncation),
                Cut(cause?.ProposedChange, MaxDelayTextLength, truncation),
                cause?.ActionKey);
        });
    }

    // One line: the pull request's address, or else the titles of the items that waited, and how long.
    private static string Evidence(FeatureDelayWait wait, Dictionary<string, string> titles, Truncation truncation)
    {
        var subject = wait.PullRequestUrl ?? string.Join(", ", wait.ItemKeys.Select(key => titles[key]));
        return $"{Cut(subject, MaxEvidenceSubjectLength, truncation)} waited {wait.Label}";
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
            earlier.Name, earlier.Total, earlier.Explained, Hours(delays.Sum(feature => feature.WaitingHours)), Hours(delays.Sum(feature => feature.BuildHours)));
    }

    private static double Hours(double sum) => Math.Round(sum, 1, MidpointRounding.AwayFromZero);

    private static string? Cut(string? text, int length, Truncation truncation)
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
        var parts = DemoWhy.Extract(row.Description);
        var why = parts.Why;
        if (why is not null && why.Length > MaxWhyLength)
        {
            why = why[..MaxWhyLength];
            truncation.Mark(true);
        }
        truncation.Mark(stories.Count > MaxStoriesPerFeature);
        return new SprintDemoFeatureData(
            row.Key, row.Title, row.State, $"/p/{projectKey}/items/{row.Key}", row.Goal, why, parts.Measure,
            [.. stories.Take(MaxStoriesPerFeature).Select(story => Story(story, tasks, tokens, truncation))],
            PlanFacts(members, reviewRounds, pullRequests, timeline, truncation),
            Retro(points, truncation, MaxRetroPointsPerFeature),
            attachmentNames,
            pullRequests,
            Math.Max(0, stories.Count - MaxStoriesPerFeature));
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

    private static SprintDemoStoryLine Story(
        StoryRow row, ILookup<Guid, TaskRow> tasks, IReadOnlyDictionary<Guid, TokenEstimateDto>? tokens, Truncation truncation)
    {
        var summary = string.IsNullOrWhiteSpace(row.Summary) ? null : row.Summary.Trim();
        if (summary is not null && summary.Length > MaxSummaryLength)
        {
            summary = summary[..MaxSummaryLength];
            truncation.Mark(true);
        }
        var criteria = (JsonSerializer.Deserialize<List<ChecklistItem>>(row.Criteria, PersistedJson.Options) ?? [])
            .Select(item => item.Text.Trim()).Where(text => text.Length > 0).ToList();
        truncation.Mark(criteria.Count > MaxCriteria);
        var taskLines = tasks[row.Id].ToList();
        truncation.Mark(taskLines.Count > MaxTasksPerStory);
        return new SprintDemoStoryLine(
            row.Key, row.Type, row.Title, row.State, tokens is null ? row.Points : null, summary,
            [.. criteria.Take(MaxCriteria)],
            [.. taskLines.Take(MaxTasksPerStory).Select(task => new SprintDemoTaskLine(task.Title, task.State))],
            tokens is null ? null : TokenLabel.Of(tokens[row.Id]));
    }

    private static SprintDemoRetroData Retro(List<PointRow> points, Truncation truncation, int limit = MaxRetroPointsPerFeature)
    {
        truncation.Mark(points.Count > limit);
        var kept = points.Take(limit).ToList();
        IReadOnlyList<SprintDemoRetroPoint> Of(string category) => [.. kept.Where(point => point.Category == category).Select(point => Point(point, truncation))];
        return new SprintDemoRetroData(Of(Categories[0]), Of(Categories[1]), Of(Categories[2]), Of(Categories[3]));
    }

    private static SprintDemoRetroPoint Point(PointRow row, Truncation truncation)
    {
        var text = row.Text;
        if (text.Length > MaxPointTextLength)
        {
            text = text[..MaxPointTextLength];
            truncation.Mark(true);
        }
        return new SprintDemoRetroPoint(row.Theme, text);
    }

    private sealed class Truncation
    {
        public bool Happened { get; private set; }

        public void Mark(bool cut) => Happened |= cut;
    }

    private sealed record HeadRow(string SprintName, string SprintGoal, string StartDate, string EndDate, bool Closed, string ProjectKey, string ProjectName, string? RepoUrl, string? BaseBranch, string Environment, Guid ProjectId);

    private sealed record FeatureRow(Guid Id, string Key, string Title, string State, string Goal, string Description);

    private sealed record StoryRow(Guid Id, Guid? FeatureId, string Key, string Type, string Title, string State, decimal? Points, string Summary, string Criteria);

    private sealed record TaskRow(Guid StoryId, string Title, string State);

    private sealed record PlanRow(Guid FeatureId, string Kind, Array Tags, string Key);

    private sealed record ReviewRow(Guid FeatureId, int Rounds);

    private sealed record PullRequestRow(Guid FeatureId, string Url);

    private sealed record AttachmentRow(Guid FeatureId, string Name);

    private sealed record PointRow(Guid? FeatureId, string Category, string Text, string? Theme);

    private sealed record ActionRow(string Key, string Title, string State);

    private sealed record CauseRow(Guid FeatureId, string Kind, string? Cause, string? ProposedChange, string? ActionKey);

    private sealed record TitleRow(string Key, string Title);

    private sealed record EarlierRow(Guid SprintId, string Name, int Total, int Explained);
}
