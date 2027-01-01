using System.Text.Json;
using Dapper;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Views.Timeline;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Timeline;

// feature_timeline over a double that returns the pinned fixture: the tool's JSON is the MCP fixture plus project and open_url.
[TestFixture]
public class FeatureTimelineToolTests : McpFixture
{
    private string _featureKey = string.Empty;

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices?.Invoke(services);
        services.AddScoped<IFeatureTimeline, FixtureFeatureTimeline>();
    };

    [OneTimeSetUp]
    public async Task ArrangeFeature()
    {
        await using var connection = await OpenDatabaseAsync();
        var feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").WithTitle("Timeline feature").InsertAsync(connection);
        _featureKey = await TimelineTestKeys.KeyAsync(connection, feature);
    }

    [Test]
    public async Task FeatureTimeline_WhenFeature_ShouldReturnTheReadsModelInMcpNaming()
    {
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var reply = await CallToolAsync(token, "feature_timeline", $$"""{"key":"{{_featureKey}}"}""");

        reply.IsToolError().ShouldBeFalse();
        var body = JsonNode.Parse(reply.Structured().GetRawText())!.AsObject();
        body["project"]!.GetValue<string>().ShouldBe("SHIP");
        body["open_url"]!.GetValue<string>().ShouldEndWith($"/p/SHIP/items/{_featureKey}");
        body.Remove("project");
        body.Remove("open_url");
        var expected = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "views", "feature-timeline-mcp.json")));
        JsonNode.DeepEquals(body, expected).ShouldBeTrue(body.ToJsonString());
    }

    [Test]
    public async Task FeatureTimeline_WhenFeature_ShouldSendAsOfLabelAndEachDaysShortLabelAndWeekStart()
    {
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var reply = await CallToolAsync(token, "feature_timeline", $$"""{"key":"{{_featureKey}}"}""");

        var body = JsonNode.Parse(reply.Structured().GetRawText())!.AsObject();
        body["as_of_label"]!.GetValue<string>().ShouldBe("Sat 24 Oct, 14:00");
        var first = body["scale"]!["days"]![0]!;
        first["short_label"]!.GetValue<string>().ShouldBe("5 Oct");
        first["week_start"]!.GetValue<bool>().ShouldBeTrue();
        body["key_dates"]![1]!["source"]!.GetValue<string>().ShouldBe("Plan captured: 4 stories and bugs, 9 tasks");
    }

    [Test]
    public async Task FeatureTimeline_WhenFeature_ShouldSummariseTasksDaysAndState()
    {
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var reply = await CallToolAsync(token, "feature_timeline", $$"""{"key":"{{_featureKey}}"}""");

        var summary = reply.ResultText();
        summary.ShouldBe($"{_featureKey} timeline: {FixtureFeatureTimeline.View.Bars.Count} tasks over 15.3 days, then open for 18.1 h, finished");
    }
}

// The same tool over the real read: only a Feature has a timeline.
[TestFixture]
public class FeatureTimelineToolTestsRealRead : McpFixture
{
    private string _storyKey = string.Empty;

    protected override bool WithProbeTools => false;

    [OneTimeSetUp]
    public async Task ArrangeStory()
    {
        await using var connection = await OpenDatabaseAsync();
        var story = await new WorkItemBuilder(SeedIds.Projects.Ship).WithTitle("A story").InsertAsync(connection);
        _storyKey = await TimelineTestKeys.KeyAsync(connection, story);
    }

    [Test]
    public async Task FeatureTimeline_WhenStoryKey_ShouldReturnNotFound()
    {
        var token = await TokenAsync(TestUser.Joel, ReadOnly);

        var reply = await CallToolAsync(token, "feature_timeline", $$"""{"key":"{{_storyKey}}"}""");

        reply.IsToolError().ShouldBeTrue();
        reply.Structured().GetProperty("error").GetProperty("code").GetString().ShouldBe(ApiErrorCodes.NotFound);
    }

    // One task worked on for 2 hours in a Feature finished that many minutes after the task's start. Mutations: say "then open for"
    // after any finish; give a build time to a Feature finished before its work started.
    [TestCase(7 * 24 * 60, "1 tasks over 2 h, then open for 6.9 days, finished")]
    [TestCase(121, "1 tasks over 2 h, finished")]
    [TestCase(-60, "1 tasks over 2 h, finished")]
    public async Task FeatureTimeline_WhenFinished_ShouldSummariseTheBuildTimeAndHowLongItStayedOpen(int finishedAfterMinutes, string expected)
    {
        var key = await FinishedFeatureAsync(finishedAfterMinutes, resolved: true);

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "feature_timeline", $$"""{"key":"{{key}}"}""");

        reply.ResultText().ShouldBe($"{key} timeline: {expected}");
    }

    [Test]
    public async Task FeatureTimeline_WhenFinishedBeforeItsWorkStarted_ShouldSummariseNoBuildTime()
    {
        var key = await FinishedFeatureAsync(-60, resolved: false);

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "feature_timeline", $$"""{"key":"{{key}}"}""");

        reply.ResultText().ShouldBe($"{key} timeline: 1 tasks, finished");
    }

    private async Task<string> FinishedFeatureAsync(int finishedAfterMinutes, bool resolved)
    {
        var started = new DateTimeOffset(2026, 10, 5, 9, 0, 0, TimeSpan.Zero);
        await using var connection = await OpenDatabaseAsync();
        async Task<Guid> StateAsync(string type, string category) => await connection.QuerySingleAsync<Guid>(
            "SELECT id FROM state WHERE project_id = @Ship AND type = @type AND category = @category ORDER BY sort_order LIMIT 1",
            new { SeedIds.Projects.Ship, type, category });
        async Task MoveAsync(Guid item, string type, string category, int revision, DateTimeOffset at) => await new RevisionBuilder(item)
            .WithRev(revision).WithChangedAt(at).WithChanges($$"""[{"field":"state","from":null,"to":"{{await StateAsync(type, category)}}"}]""").InsertAsync(connection);

        var feature = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").InsertAsync(connection);
        var story = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("story").WithParent(feature).InsertAsync(connection);
        var task = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("task").WithParent(story).InsertAsync(connection);
        await MoveAsync(task, "task", "inProgress", 2, started);
        if (resolved)
        {
            await MoveAsync(task, "task", "resolved", 3, started.AddHours(2));
        }

        await MoveAsync(feature, "feature", "completed", 2, started.AddMinutes(finishedAfterMinutes));
        await connection.ExecuteAsync(
            "UPDATE work_item SET state_id = @state WHERE id = @feature", new { state = await StateAsync("feature", "completed"), feature });
        return await TimelineTestKeys.KeyAsync(connection, feature);
    }
}

internal static class TimelineTestKeys
{
    public static Task<string> KeyAsync(Npgsql.NpgsqlConnection connection, Guid id)
        => connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id });
}
