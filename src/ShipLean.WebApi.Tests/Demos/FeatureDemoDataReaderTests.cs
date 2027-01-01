using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Demos.Data;
using ShipLean.Application.Features.Demos.Feature.Data;
using ShipLean.Application.Features.Mcp.Backlog;
using ShipLean.Application.Features.Timeline;
using ShipLean.Application.Features.Timeline.Delays;
using ShipLean.Application.Features.Timeline.Facts;
using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Contracts;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Views.Timeline;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Retros;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Retros;

namespace ShipLean.WebApi.Tests.Demos;

// The real IFeatureDemoData over rows arranged straight into the test database. Every test has a project of its own. The reads run with
// no current user, as the read for a waiting demo may run as someone who didn't ask.
[TestFixture]
public class FeatureDemoDataReaderTests : ApiFixture
{
    private static readonly Guid Joel = SeedIds.Users.Joel;
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };
    private static readonly DateTimeOffset T0 = new(2026, 2, 17, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Read_WhenStoriesAreInOldSprintsOrNone_ShouldIncludeThemAll()
    {
        await using var world = await WorldAsync();
        var feature = await world.ItemAsync("feature", "Reporting", state: "Closed", description: "## Why\n\nFinance asks by hand.\n\n- **Measure:** Requests a week.");
        await world.SetAsync(feature, "Numbers without asking");
        await world.FinishedAtAsync(feature, new DateTimeOffset(2026, 10, 24, 23, 30, 0, TimeSpan.Zero));
        var old = await RetroArrangement.SprintAsync(world.Connection, world.Project.Id, "Old", new DateOnly(2025, 1, 6), new DateOnly(2025, 1, 19));
        var last = await RetroArrangement.SprintAsync(world.Connection, world.Project.Id, "Last", new DateOnly(2026, 9, 7), new DateOnly(2026, 9, 20));
        var first = await world.ItemAsync("story", "In an old sprint", parent: feature, state: "Closed", sprint: old, points: 3, criteria: ["It opens"]);
        await world.ItemAsync("task", "Build it", parent: first, state: "Closed");
        await world.ItemAsync("story", "In no sprint", parent: feature, state: "Closed");
        await world.ItemAsync("bug", "In a later sprint", parent: feature, state: "Closed", sprint: last);
        await world.ItemAsync("story", "Still open", parent: feature, state: "Active");
        await world.ItemAsync("story", "Resolved, not closed", parent: feature, state: "Resolved");
        await world.ItemAsync("story", "Removed", parent: feature, state: "Removed");

        var data = await ReadAsync(feature);

        var part = data.Parts.ShouldHaveSingleItem();
        part.Stories.Select(story => story.Title).ShouldBe(["In an old sprint", "In no sprint", "In a later sprint"]);
        part.Stories[0].Points.ShouldBe(3m);
        part.Stories[0].Criteria.ShouldBe(["It opens"]);
        part.Stories[0].Tasks.ShouldBe([new SprintDemoTaskLine("Build it", "Closed")]);
        part.Goal.ShouldBe("Numbers without asking");
        part.Why.ShouldBe("Finance asks by hand.");
        part.Measure.ShouldBe("Requests a week.");
        data.Feature.ShouldBe(new FeatureDemoFeature(part.Key, "Reporting", $"/p/{world.Project.Key}/items/{part.Key}", new DateOnly(2026, 10, 24)));
        data.Project.ShouldBe(new SprintDemoProject(world.Project.Key, $"Project {world.Project.Key}", null, null, string.Empty));
        data.Truncated.ShouldBeFalse();
    }

    [TestCase(DemoMeasures.FieldOnly)]
    [TestCase(DemoMeasures.DescriptionOnly)]
    [TestCase(DemoMeasures.Both)]
    [TestCase(DemoMeasures.SuggestedOnly)]
    [TestCase(DemoMeasures.UsageToConfirm)]
    [TestCase(DemoMeasures.Neither)]
    public async Task Read_ShouldTakeTheMeasureFromTheFieldElseTheDescriptionAndNeverAPlaceholder(string source)
    {
        var (description, field, expected) = DemoMeasures.Case(source);
        await using var world = await WorldAsync();
        var feature = await world.ItemAsync("feature", "Reporting", state: "Closed", description: description);
        await DemoMeasures.SaveAsync(Host.Services, feature, field);

        var data = await ReadAsync(feature);

        var part = data.Parts.ShouldHaveSingleItem();
        part.Measure.ShouldBe(expected);
        part.Why.ShouldBe(DemoMeasures.ExpectedWhy);
    }

    [Test]
    public async Task Read_WhenFeaturesAreUnderIt_ShouldGiveOnePartEach()
    {
        await using var world = await WorldAsync();
        var root = await world.ItemAsync("feature", "Root", state: "Closed");
        var second = await world.ItemAsync("feature", "Second", parent: root, state: "Closed");
        var first = await world.ItemAsync("feature", "First", parent: root, state: "Closed");
        var removed = await world.ItemAsync("feature", "Removed", parent: root, state: "Removed");
        var deep = await world.ItemAsync("feature", "Under the removed one", parent: removed, state: "Closed");
        await world.Connection.ExecuteAsync("UPDATE work_item SET backlog_order = '1' WHERE id = @first", new { first });
        await world.ItemAsync("story", "Root story", parent: root, state: "Closed");
        await world.ItemAsync("story", "Second story", parent: second, state: "Closed");
        await world.ItemAsync("story", "First story", parent: first, state: "Closed");
        var orphan = await world.ItemAsync("story", "Story of the removed Feature", parent: removed, state: "Closed");
        await world.ItemAsync("story", "Deep story", parent: deep, state: "Closed");
        await world.ItemAsync("story", "Deep open story", parent: deep);
        await world.Connection.ExecuteAsync("UPDATE work_item SET backlog_order = '0' WHERE id = @orphan", new { orphan });

        var data = await ReadAsync(root);
        var page = await PageAsync(world, root);

        data.Parts.Select(part => part.Title).ShouldBe(["Root", "First", "Second", "Under the removed one"]);
        data.Parts.Select(part => part.Stories.Select(story => story.Title).ToList()).ShouldBe(
            [["Story of the removed Feature", "Root story"], ["First story"], ["Second story"], ["Deep story"]]);
        // The page lists the same Features in the same order, and the same closed stories in each.
        var listed = page.Covered.Where(item => item.Type == WorkItemTypeId.Feature).Select(item => item.Key);
        data.Parts.Select(part => part.Key).ShouldBe([page.FeatureKey, .. listed]);
        foreach (var part in data.Parts)
        {
            part.Stories.Select(story => story.Key).ShouldBe(page.Covered
                .Where(item => item.Type != WorkItemTypeId.Feature && item.FeatureKey == part.Key && item.State.Category == StateCategory.Completed)
                .Select(item => item.Key));
        }
        data.OmittedFeatures.ShouldBeEmpty();
        data.Truncated.ShouldBeFalse();
    }

    [Test]
    public async Task Read_WhenANestedFeatureHasNothingClosed_ShouldKeepItsPartEmpty()
    {
        await using var world = await WorldAsync();
        var root = await world.ItemAsync("feature", "Root", state: "Closed");
        var nested = await world.ItemAsync("feature", "Scheduled", parent: root);
        await world.ItemAsync("story", "Done", parent: root, state: "Closed");
        await world.ItemAsync("story", "Not yet", parent: nested, state: "Active");

        var data = await ReadAsync(root);

        data.Parts.Select(part => part.Title).ShouldBe(["Root", "Scheduled"]);
        data.Parts[1].Stories.ShouldBeEmpty();
        data.Parts[1].StoriesOmitted.ShouldBe(0);
        data.Parts[1].State.ShouldBe("New");
        data.Truncated.ShouldBeFalse();
    }

    [Test]
    public async Task Read_WhenOverTheFeatureLimit_ShouldNameTheRestAndSayTruncated()
    {
        await using var world = await WorldAsync();
        var root = await world.ItemAsync("feature", "Feature 1", state: "Closed");
        for (var i = 2; i <= FeatureDemoCoverage.MaxFeatures + 2; i++)
        {
            var under = await world.ItemAsync("feature", $"Feature {i}", parent: root, state: "Closed");
            await world.ItemAsync("story", $"Story {i}", parent: under, state: "Closed");
        }
        var last = await world.Connection.ExecuteScalarAsync<Guid>(
            "SELECT id FROM work_item WHERE project_id = @Id AND title = 'Feature 42'", new { world.Project.Id });
        var retro = await world.Seed.RetroAsync(new RetroSeedRetro(Joel, WorkItemId: last));
        await world.Seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentWell, "From a Feature over the limit."));

        var data = await ReadAsync(root);
        var page = await PageAsync(world, root);

        data.Parts.Count.ShouldBe(FeatureDemoCoverage.MaxFeatures);
        data.OmittedFeatures.Select(feature => feature.Title).ShouldBe(["Feature 41", "Feature 42"]);
        data.Parts.SelectMany(part => part.Stories).Select(story => story.Title).ShouldNotContain("Story 41");
        data.Parts.Select(part => part.Key).Concat(data.OmittedFeatures.Select(feature => feature.Key)).ShouldBe(
            [page.FeatureKey, .. page.Covered.Where(item => item.Type == WorkItemTypeId.Feature).Select(item => item.Key)]);
        data.Retro.WentWell.Select(point => point.Text).ShouldBe(["From a Feature over the limit."]);
        data.Truncated.ShouldBeTrue();
    }

    [Test]
    public async Task Read_WhenRetrosSpanThePartsAndNone_ShouldPlaceEachPointOnce()
    {
        await using var world = await WorldAsync();
        var root = await world.ItemAsync("feature", "Root", state: "Closed");
        var nested = await world.ItemAsync("feature", "Nested", parent: root, state: "Closed");
        var removed = await world.ItemAsync("feature", "Removed", parent: root, state: "Removed");
        var story = await world.ItemAsync("story", "Open story", parent: nested);
        var orphan = await world.ItemAsync("bug", "Under the removed one", parent: removed, state: "Closed");
        var task = await world.ItemAsync("task", "A task", parent: story);
        var elsewhere = await world.ItemAsync("feature", "Not under it", state: "Closed");
        var sprint = await RetroArrangement.SprintAsync(world.Connection, world.Project.Id, "Any", new DateOnly(2026, 2, 16), new DateOnly(2026, 3, 1));
        await PointAsync(world, root, "On the Feature.");
        await PointAsync(world, nested, "On a Feature under it.");
        await PointAsync(world, story, "On a story under that.");
        await PointAsync(world, orphan, "On the bug of the removed Feature.");
        await PointAsync(world, task, "On a task.");
        await PointAsync(world, removed, "On the removed Feature.");
        await PointAsync(world, elsewhere, "On another Feature.");
        var sprintLevel = await world.Seed.RetroAsync(new RetroSeedRetro(Joel, RetroRole.Person, SprintId: sprint));
        await world.Seed.PointAsync(sprintLevel, new RetroSeedPoint(RetroCategory.WentWell, "On a sprint."));

        var data = await ReadAsync(root);

        data.Parts[0].Retro.WentWell.Select(point => point.Text).ShouldBe(["On the Feature.", "On the bug of the removed Feature."]);
        data.Parts[1].Retro.WentWell.Select(point => point.Text).ShouldBe(["On a Feature under it.", "On a story under that."]);
        data.Retro.WentWell.Select(point => point.Text).ShouldBe(["On a task.", "On the removed Feature."]);
    }

    [Test]
    public async Task Read_WhenTheFeatureHasAnAnalysis_ShouldTakeCausesAndActionsFromIt()
    {
        await using var world = await WorldAsync();
        var root = await world.ItemAsync("feature", "Root", state: "Closed");
        var story = await world.ItemAsync("story", "First", parent: root, state: "Closed", tags: ["wave:1"]);
        var later = await world.ItemAsync("story", "Second", parent: root, state: "Closed", tags: ["wave:2"]);
        var build = await world.ItemAsync("task", "Build", parent: story);
        var check = await world.ItemAsync("task", "Check", parent: later);
        // The Feature keeps its own creation time: that move made it Closed, so it says when it finished.
        await world.CreatedAtAsync(T0.AddHours(-1), story, later, build, check);
        await world.MoveAsync(build, 2, T0, "Active");
        await world.MoveAsync(build, 3, T0.AddHours(4), "Resolved");
        await world.MoveAsync(check, 2, T0.AddHours(36), "Active");
        await world.MoveAsync(check, 3, T0.AddHours(46), "Resolved");
        var fromDelay = await world.ItemAsync("action", "Say who is next");
        var fromPattern = await world.ItemAsync("action", "Pin the image");
        var fromPoint = await world.ItemAsync("action", "Ask for the merge");
        var removed = await world.ItemAsync("action", "Dropped", state: "Removed");
        var fromOlder = await world.ItemAsync("action", "From an older analysis");
        await world.ItemAsync("action", "Linked to nothing");
        var older = await world.AnalysisAsync(T0.AddDays(10), featureId: root);
        await world.DelayAsync(older, root, "betweenTasks", "An older cause.", "An older change.", fromOlder);
        var newest = await world.AnalysisAsync(T0.AddDays(11), featureId: root);
        await world.DelayAsync(newest, root, "betweenTasks", "Nobody picked it up.", "Say who is next.", fromDelay);
        var archived = await world.AnalysisAsync(T0.AddDays(12), featureId: root, archived: true);
        await world.DelayAsync(archived, root, "betweenTasks", "An archived cause.", "No change.");
        await PatternFixAsync(world, newest, fromPattern);
        await PatternFixAsync(world, newest, removed);
        var point = await PointAsync(world, story, "A point.");
        await world.Connection.ExecuteAsync(
            """
            INSERT INTO retro_action (work_item_id, project_id) VALUES (@fromPoint, @Id);
            INSERT INTO retro_action_point (work_item_id, point_id, position) VALUES (@fromPoint, @point, 0);
            """,
            new { fromPoint, world.Project.Id, point });
        // An action item of another project over the same point stays out.
        var other = new DemoDataWorld(world.Connection, await ArrangedProject.CreateAsync(world.Connection, (Joel, ProjectRole.Member)));
        var foreign = await other.ItemAsync("action", "Of another project");
        var second = await PointAsync(world, story, "Another point.");
        await world.Connection.ExecuteAsync(
            """
            INSERT INTO retro_action (work_item_id, project_id) VALUES (@foreign, @Id);
            INSERT INTO retro_action_point (work_item_id, point_id, position) VALUES (@foreign, @second, 0);
            """,
            new { foreign, other.Project.Id, second });

        var data = await ReadAsync(root);

        var delay = data.Parts[0].Delays.ShouldHaveSingleItem(JsonSerializer.Serialize(data, Wire));
        delay.Cause.ShouldBe("Nobody picked it up.");
        delay.ProposedChange.ShouldBe("Say who is next.");
        delay.ActionKey.ShouldBe(await world.KeyAsync(fromDelay));
        data.ActionItems.Select(action => action.Title).ShouldBe(["Say who is next", "Pin the image", "Ask for the merge"]);
        data.DelaySummary.ShouldBe(new FeatureDemoDelaySummary(1, 1, 32, 46));
        data.Parts[0].Plan.ShouldNotBeNull().Timing.ShouldNotBeNull().Waves.Select(wave => wave.Label).ShouldBe(["1", "2"]);

        // The analysis can send its action item to another project: the delay keeps its cause and names no item.
        await world.Connection.ExecuteAsync("UPDATE retro_analysis_delay SET action_work_item_id = @foreign WHERE analysis_id = @newest", new { foreign, newest });

        var sentAway = await ReadAsync(root);

        var unnamed = sentAway.Parts[0].Delays.ShouldHaveSingleItem();
        unnamed.Cause.ShouldBe("Nobody picked it up.");
        unnamed.ActionKey.ShouldBeNull();
        sentAway.ActionItems.Select(action => action.Title).ShouldBe(["Pin the image", "Ask for the merge"]);
    }

    [Test]
    public async Task Read_WhenFeaturesUnderItHaveTheirOwnAnalyses_ShouldTakeEachPartsCausesFromItsOwn()
    {
        await using var world = await WorldAsync();
        var root = await world.ItemAsync("feature", "Root", state: "Closed");
        var analysed = await world.ItemAsync("feature", "Analysed", parent: root, state: "Closed");
        var unanalysed = await world.ItemAsync("feature", "Not analysed", parent: root, state: "Closed");
        foreach (var feature in new[] { root, analysed, unanalysed })
        {
            await DelayedAsync(world, feature);
        }
        var shared = await world.ItemAsync("action", "Say who is next");
        var own = await world.ItemAsync("action", "Pin the image");
        var stale = await world.ItemAsync("action", "From an older analysis");
        var older = await world.AnalysisAsync(T0.AddDays(10), featureId: analysed);
        await world.DelayAsync(older, analysed, "betweenTasks", "An older cause.", "An older change.", stale);
        var newest = await world.AnalysisAsync(T0.AddDays(11), featureId: analysed);
        await world.DelayAsync(newest, analysed, "betweenTasks", "Its own cause.", "Its own change.", own);
        await world.DelayAsync(newest, analysed, "blocked", "Another wait.", "Unblock sooner.", shared);
        var ofRoot = await world.AnalysisAsync(T0.AddDays(12), featureId: root);
        await world.DelayAsync(ofRoot, root, "betweenTasks", "The root's cause.", "The root's change.", shared);
        // The demo Feature's analysis says nothing for the Features under it.
        await world.DelayAsync(ofRoot, unanalysed, "betweenTasks", "Said from above.", "No change.");

        var data = await ReadAsync(root);

        data.Parts.Select(part => part.Title).ShouldBe(["Root", "Analysed", "Not analysed"]);
        var delays = data.Parts.Select(part => part.Delays.ShouldHaveSingleItem()).ToList();
        delays.Select(delay => delay.Cause).ShouldBe(["The root's cause.", "Its own cause.", null]);
        delays.Select(delay => delay.ActionKey).ShouldBe([await world.KeyAsync(shared), await world.KeyAsync(own), null]);
        data.ActionItems.Select(action => action.Title).ShouldBe(["Say who is next", "Pin the image"]);
        data.DelaySummary.ShouldNotBeNull().Explained.ShouldBe(2);
    }

    [Test]
    public async Task Read_WhenTheFeatureIsVeryLarge_ShouldFitTheBudgetAndSayTruncated()
    {
        await using var world = await WorldAsync();
        var root = await world.ItemAsync("feature", "Root", state: "Closed", description: $"## Why\n\n{new string('w', 3000)}");
        var parents = new List<Guid> { root };
        for (var i = 0; i < 9; i++)
        {
            parents.Add(await world.ItemAsync("feature", $"Nested {i}", parent: root, state: "Closed"));
        }
        var criteria = Enumerable.Range(0, 10).Select(i => $"Criterion {i} {new string('c', 100)}").ToArray();
        foreach (var parent in parents)
        {
            for (var i = 0; i < 60; i++)
            {
                await world.ItemAsync("story", $"Story {i} {new string('t', 200)}", parent: parent, state: "Closed", description: new string('s', 600), criteria: criteria);
            }
        }
        var loose = await world.ItemAsync("story", "Open", parent: root);
        await PointAsync(world, await world.ItemAsync("task", "A task", parent: loose), "A point of no part.");

        var data = await ReadAsync(root);

        SprintDemoDataBudget.Size(data).ShouldBeLessThanOrEqualTo(SprintDemoDataBudget.MaxBytes);
        data.Truncated.ShouldBeTrue();
        data.Parts.Count.ShouldBe(parents.Count);
        // Every story is either there or counted as left out, the 10 over each part's limit too.
        data.Parts.ShouldAllBe(part => part.Stories.Count + part.StoriesOmitted == 60);
        data.Parts.Sum(part => part.StoriesOmitted).ShouldBeGreaterThan(10 * parents.Count);
        data.Parts.SelectMany(part => part.Stories).ShouldNotBeEmpty();
        // The points of no part come last, whole or not at all: with stories cut for size there is no room to give them back.
        data.Retro.WentWell.ShouldBeEmpty();
    }

    [Test]
    public async Task Read_WhenAFailureLogExists_ShouldNotIncludeIt()
    {
        await using var world = await WorldAsync();
        var root = await world.ItemAsync("feature", "Root", state: "Closed");
        var story = await world.ItemAsync("story", "Visible story", parent: root, state: "Closed");
        var task = await world.ItemAsync("task", "Visible task", parent: story);
        var retro = await world.Seed.RetroAsync(new RetroSeedRetro(Joel, WorkItemId: story, AgentName: "SENTINEL-AGENT-1180"));
        await world.Seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentBadly, "Visible point.", RootCause: "SENTINEL-ROOT-CAUSE-5521"));
        await world.Seed.FailureAsync(retro, RetroFailureKind.Blocker, "SENTINEL-FAILURE-LOG-7731 stack trace");
        await new CommentBuilder(task).WithBody("Report · done SENTINEL-REPORT-9042").InsertAsync(world.Connection);
        await new CommentBuilder(story).WithBody("SENTINEL-STORY-COMMENT-6655").InsertAsync(world.Connection);

        var json = JsonSerializer.Serialize(await ReadAsync(root), Wire);

        json.ShouldContain("Visible point.");
        json.ShouldContain("Visible task");
        json.ShouldNotContain("SENTINEL");
    }

    [Test]
    public async Task Read_WhenTheProjectEstimatesInTokens_ShouldAnswerOverAPoolOfOne()
    {
        DapperTypeHandlers.Register();
        await using var database = await ShipLeanDatabase.CloneSeedAsync();
        var single = new NpgsqlConnectionStringBuilder(DatabaseServices.PinUtc(database.ConnectionString)) { MaxPoolSize = 1, Timeout = 2 };
        await using var source = NpgsqlDataSource.Create(single.ConnectionString);
        await using var connection = await database.OpenAsync();
        var world = new DemoDataWorld(connection, await ArrangedProject.CreateAsync(connection, (Joel, ProjectRole.Member)));
        var root = await world.ItemAsync("feature", "Root", state: "Closed");
        var story = await world.ItemAsync("story", "Story", parent: root, state: "Closed", points: 3);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = 60000 WHERE id = @story; UPDATE project SET estimate_unit = 'tokens' WHERE id = @Id", new { story, world.Project.Id });
        var reader = Reader(source, source);

        var data = await reader.ReadAsync(root);

        var line = data.Parts.Single().Stories.Single();
        line.Estimate.ShouldBe("60k");
        line.Points.ShouldBeNull();
    }

    [Test]
    public async Task Read_WhenThereAreFortyFeaturesAndThousandsOfItems_ShouldAskTheSameNumberOfQueries()
    {
        DapperTypeHandlers.Register();
        await using var database = await ShipLeanDatabase.CloneSeedAsync();
        await using var source = NpgsqlDataSource.Create(DatabaseServices.PinUtc(database.ConnectionString));
        await using var connection = await database.OpenAsync();
        var world = new DemoDataWorld(connection, await ArrangedProject.CreateAsync(connection, (Joel, ProjectRole.Member)));
        var one = await world.ItemAsync("feature", "One", state: "Closed");
        await world.ItemAsync("story", "Story", parent: one, state: "Closed");
        var many = await world.ItemAsync("feature", "Many", state: "Closed");
        await ArrangeManyAsync(world, many, FeatureDemoCoverage.MaxFeatures - 1);
        // The timelines and the delays are asked Feature by Feature, as for a sprint; they are not counted here.
        var reader = Reader(source, source);

        var (_, forOne) = await CountAsync(() => reader.ReadAsync(one));
        var (data, forMany) = await CountAsync(() => reader.ReadAsync(many));

        forOne.ShouldBeGreaterThan(5);
        forMany.ShouldBe(forOne);
        data.Parts.Count.ShouldBe(FeatureDemoCoverage.MaxFeatures);
        data.Parts.Sum(part => part.Stories.Count + part.StoriesOmitted).ShouldBe(39 * 30);
    }

    private static async Task<(FeatureDemoData Data, int Commands)> CountAsync(Func<Task<FeatureDemoData>> read)
    {
        var commands = 0;
        using var test = new Activity("feature-demo-data-test").Start();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Npgsql",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == test.TraceId && activity.Tags.Any(tag => tag.Key is "db.statement" or "db.query.text"))
                {
                    Interlocked.Increment(ref commands);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
        var data = await read();
        return (data, commands);
    }

    // Features under the root, each with 30 closed stories of two tasks.
    private static async Task ArrangeManyAsync(DemoDataWorld world, Guid root, int features)
    {
        var under = new List<Guid>();
        for (var i = 0; i < features; i++)
        {
            under.Add(await world.ItemAsync("feature", $"Under {i}", parent: root, state: "Closed"));
        }

        await world.Connection.ExecuteAsync(
            """
            WITH stories AS (
                SELECT gen_random_uuid() AS id, f.id AS parent, (100000 + (f.n - 1) * 30 + s)::int AS number
                FROM unnest(@under) WITH ORDINALITY f(id, n) CROSS JOIN generate_series(1, 30) s
            ), items AS (
                SELECT id, parent, 'feature' AS parent_type, 'story' AS type, number FROM stories
                UNION ALL
                SELECT gen_random_uuid(), id, 'story', 'task', number * 10 + t FROM stories CROSS JOIN generate_series(1, 2) t
            )
            INSERT INTO work_item (id, project_id, number, key, type, title, state_id, backlog_order, parent_id, parent_type, created_at)
            SELECT i.id, @project, i.number, @prefix || i.number, i.type, 'Item',
                   (SELECT s.id FROM state s WHERE s.project_id = @project AND s.type = i.type AND s.category = 'completed'),
                   lpad(i.number::text, 8, '0'), i.parent, i.parent_type, now()
            FROM items i
            ORDER BY i.type
            """,
            new { under = under.ToArray(), project = world.Project.Id, prefix = world.Project.Key + "-" });
    }

    // Two stories in two waves whose tasks were worked 32 hours apart: one big delay between tasks.
    private static async Task DelayedAsync(DemoDataWorld world, Guid feature)
    {
        var story = await world.ItemAsync("story", "First", parent: feature, state: "Closed", tags: ["wave:1"]);
        var later = await world.ItemAsync("story", "Second", parent: feature, state: "Closed", tags: ["wave:2"]);
        var build = await world.ItemAsync("task", "Build", parent: story);
        var check = await world.ItemAsync("task", "Check", parent: later);
        await world.CreatedAtAsync(T0.AddHours(-1), story, later, build, check);
        await world.MoveAsync(build, 2, T0, "Active");
        await world.MoveAsync(build, 3, T0.AddHours(4), "Resolved");
        await world.MoveAsync(check, 2, T0.AddHours(36), "Active");
        await world.MoveAsync(check, 3, T0.AddHours(46), "Resolved");
    }

    private static async Task<Guid> PointAsync(DemoDataWorld world, Guid itemId, string text)
    {
        var retro = await world.Seed.RetroAsync(new RetroSeedRetro(Joel, WorkItemId: itemId));
        return await world.Seed.PointAsync(retro, new RetroSeedPoint(RetroCategory.WentWell, text));
    }

    private static async Task PatternFixAsync(DemoDataWorld world, Guid analysisId, Guid actionId)
    {
        var pattern = Guid.NewGuid();
        await world.Connection.ExecuteAsync(
            """
            INSERT INTO retro_pattern (id, analysis_id, ref, kind, title, lesson, rank) VALUES (@pattern, @analysisId, @ref, 'problem', 'A pattern', 'A lesson', 1);
            INSERT INTO retro_pattern_fix (id, pattern_id, title, fix_type, enforcement, reason, action_work_item_id, rank)
            VALUES (@id, @pattern, 'A fix', 'test', 'notCaught', 'Because.', @actionId, 1);
            """,
            new { pattern, analysisId, @ref = pattern.ToString(), id = Guid.NewGuid(), actionId });
    }

    private async Task<FeatureDemoData> ReadAsync(Guid featureId)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IFeatureDemoData>().ReadAsync(featureId);
    }

    private async Task<FeatureDemoDto> PageAsync(DemoDataWorld world, Guid featureId)
    {
        using var response = await Api.ActingAs(TestUser.Joel).GetAsync($"api/projects/{world.Project.Id}/work-items/by-key/{await world.KeyAsync(featureId)}/demo");
        response.EnsureSuccessStatusCode();
        return JsonSerializer.Deserialize<FeatureDemoDto>(await response.Content.ReadAsStringAsync(), Wire)!;
    }

    private async Task<Arranged> WorldAsync()
    {
        var connection = await OpenDatabaseAsync();
        return new Arranged(connection, await ArrangedProject.CreateAsync(connection, (Joel, ProjectRole.Member)));
    }

    // Owns the connection until the test ends.
    private sealed class Arranged(NpgsqlConnection connection, ArrangedProject project) : DemoDataWorld(connection, project), IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Connection.DisposeAsync();
    }

    private static FeatureDemoDataReader Reader(NpgsqlDataSource source, NpgsqlDataSource estimates)
    {
        var facts = new TimelineFactsReader(source);
        var backlog = new BacklogReads(source);
        return new FeatureDemoDataReader(
            source,
            new UncountedTimelines(new FeatureTimelineReads(facts, TimeProvider.System)),
            new UncountedDelays(new FeatureDelaysReader(facts, backlog, TimeProvider.System)),
            new TokenEstimates(estimates));
    }

    // Runs a read in a trace of its own, so its queries are not counted with the caller's.
    private static async Task<T> ApartAsync<T>(Func<Task<T>> read)
    {
        var caller = Activity.Current;
        Activity.Current = null;
        using var apart = new Activity("per-feature").Start();
        try
        {
            return await read();
        }
        finally
        {
            Activity.Current = caller;
        }
    }

    private sealed class UncountedTimelines(IFeatureTimelineReads timelines) : IFeatureTimelineReads
    {
        public Task<FeatureTimelineViewDto> ReadUtcAsync(Guid projectId, Guid featureId, CancellationToken cancellationToken)
            => ApartAsync(() => timelines.ReadUtcAsync(projectId, featureId, cancellationToken));
    }

    private sealed class UncountedDelays(IFeatureDelays delays) : IFeatureDelays
    {
        public Task<IReadOnlyList<FeatureDelays>> ForFeaturesAsync(Guid projectId, IReadOnlyList<Guid> featureIds, CancellationToken cancellationToken)
            => ApartAsync(() => delays.ForFeaturesAsync(projectId, featureIds, cancellationToken));

        public Task<IReadOnlyList<FeatureDelays>> ForSprintAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken)
            => ApartAsync(() => delays.ForSprintAsync(projectId, sprintId, cancellationToken));
    }
}
