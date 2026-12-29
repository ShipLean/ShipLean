using System.Text.Json;
using Dapper;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Sprint;

// The sprint, backlog and progress tools in a project that estimates in tokens (SHIP-177 contracts C2, C3, C6 and C8), with
// plan_sprint and end_sprint in points beside them. Every test sets EMPT's unit and parks what earlier tests left behind.
[TestFixture]
public class EstimateSprintToolsTests : SprintFixture
{
    private const string NoCapacity = "This project estimates in tokens, so sprints have no capacity or velocity.";

    [Test]
    public async Task PlanSprint_WhenProjectInTokens_ShouldProposeNoCut()
    {
        await StartAsync("tokens");
        await AddSprintAsync("T nocut", 1, 14);
        var story = await AddAsync("story", "Nocut a", 60_000);
        await AddAsync("story", "Nocut b");

        var reply = await CallAsync("plan_sprint", """{"project":"EMPT","sprint":"T nocut"}""");

        var result = reply.Structured();
        result.GetProperty("room").ValueKind.ShouldBe(JsonValueKind.Null);
        result.GetProperty("needs_points_limit").GetBoolean().ShouldBeFalse();
        result.GetProperty("already_in_sprint").ValueKind.ShouldBe(JsonValueKind.Null);
        result.GetProperty("items").GetArrayLength().ShouldBe(0);
        result.GetProperty("plan").ValueKind.ShouldBe(JsonValueKind.Null);
        result.GetProperty("next_in_stack").GetArrayLength().ShouldBe(2);
        var first = result.GetProperty("next_in_stack")[0];
        first.GetProperty("key").GetString().ShouldBe(await KeyOfAsync(story));
        first.GetProperty("points").ValueKind.ShouldBe(JsonValueKind.Null);
        first.GetProperty("estimate").GetProperty("label").GetString().ShouldBe("60k");
        Warnings(result).ShouldBe([NoCapacity]);
    }

    [Test]
    public async Task PlanSprint_WhenPointsLimitSent_ShouldRefuse()
    {
        await StartAsync("tokens");
        await AddSprintAsync("T limit", 1, 14);

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWritePlan), "plan_sprint", """{"project":"EMPT","sprint":"T limit","points_limit":3}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        error.GetProperty("field").GetString().ShouldBe("points_limit");
        error.GetProperty("message").GetString().ShouldBe(NoCapacity);
    }

    [Test]
    public async Task PlanSprint_WhenKeysSentInTokens_ShouldPreviewThenMoveWithTotals()
    {
        await StartAsync("tokens");
        var sprint = await AddSprintAsync("T keys", 1, 14);
        await AddAsync("story", "Keys already", 40_000, sprint: sprint);
        var a = await AddAsync("story", "Keys a", 60_000);
        var left = await AddAsync("story", "Keys left", 5_000);
        var b = await AddAsync("story", "Keys b");
        var keys = JsonSerializer.Serialize(new[] { await KeyOfAsync(b), await KeyOfAsync(a) });

        var preview = (await CallAsync("plan_sprint", $$"""{"project":"EMPT","sprint":"T keys","keys":{{keys}}}""")).Structured();

        Keys(preview).ShouldBe([await KeyOfAsync(a), await KeyOfAsync(b)]);
        preview.GetProperty("items_points").ValueKind.ShouldBe(JsonValueKind.Null);
        ShouldTotal(preview.GetProperty("already_in_sprint_tokens"), 40_000, 40_000, 0);
        ShouldTotal(preview.GetProperty("items_tokens"), 60_000, 60_000, 1);
        Warnings(preview).ShouldContain(NoCapacity);
        (await SprintOfAsync(a)).ShouldBeNull();

        var applied = (await CallAsync("plan_sprint", $$"""{"project":"EMPT","plan":"{{preview.GetProperty("plan").GetString()}}"}""")).Structured();

        applied.GetProperty("applied").GetBoolean().ShouldBeTrue();
        applied.GetProperty("items_points").ValueKind.ShouldBe(JsonValueKind.Null);
        ShouldTotal(applied.GetProperty("items_tokens"), 60_000, 60_000, 1);
        applied.GetProperty("items")[0].GetProperty("estimate").GetProperty("label").GetString().ShouldBe("60k");
        (await SprintOfAsync(a)).ShouldBe(sprint);
        (await SprintOfAsync(b)).ShouldBe(sprint);
        (await SprintOfAsync(left)).ShouldBeNull();
    }

    [Test]
    public async Task PlanSprint_WhenKeysSentInPoints_ShouldRefuse()
    {
        await StartAsync("points");
        await AddSprintAsync("P keys", 1, 14, capacity: 8);
        var a = await AddStoryAsync("Points keys", 3);

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWritePlan), "plan_sprint", $$"""{"project":"EMPT","sprint":"P keys","keys":["{{await KeyOfAsync(a)}}"]}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        reply.Structured().GetProperty("error").GetProperty("field").GetString().ShouldBe("keys");
    }

    [Test]
    public async Task PlanSprint_WhenProjectInPoints_ShouldAnswerWithoutTokens()
    {
        await StartAsync("points");
        await AddSprintAsync("P plan", 1, 14, capacity: 8);
        await AddStoryAsync("Points plan", 3);

        var preview = (await CallAsync("plan_sprint", """{"project":"EMPT","sprint":"P plan"}""")).Structured();
        var applied = (await CallAsync("plan_sprint", $$"""{"project":"EMPT","plan":"{{preview.GetProperty("plan").GetString()}}"}""")).Structured();

        foreach (var result in new[] { preview, applied })
        {
            result.GetProperty("items_points").GetDecimal().ShouldBe(3m);
            result.GetProperty("items")[0].GetProperty("estimate").ValueKind.ShouldBe(JsonValueKind.Null);
            result.TryGetProperty("items_tokens", out _).ShouldBeFalse();
            result.TryGetProperty("already_in_sprint_tokens", out _).ShouldBeFalse();
        }
    }

    [Test]
    public async Task EndSprint_WhenProjectInTokens_ShouldPreviewThenApplyWithTotals()
    {
        await StartAsync("tokens");
        var sprint = await AddSprintAsync("T end", -20, -7);
        var open = await AddAsync("story", "End open", 100_000, sprint: sprint);
        await AddAsync("story", "End done", 30_000, sprint: sprint, state: "completed");

        var preview = (await CallAsync("end_sprint", """{"project":"EMPT","sprint":"T end","to":"backlog"}""")).Structured();
        var applied = (await CallAsync("end_sprint", $$"""{"project":"EMPT","plan":"{{preview.GetProperty("plan").GetString()}}"}""")).Structured();

        foreach (var result in new[] { preview, applied })
        {
            result.GetProperty("items_points").ValueKind.ShouldBe(JsonValueKind.Null);
            result.GetProperty("items")[0].GetProperty("points").ValueKind.ShouldBe(JsonValueKind.Null);
            result.GetProperty("items")[0].GetProperty("estimate").GetProperty("label").GetString().ShouldBe("100k");
            ShouldTotal(result.GetProperty("items_tokens"), 100_000, 100_000, 0);
            ShouldTotal(result.GetProperty("sprint_tokens"), 130_000, 100_000, 0);
            Warnings(result).ShouldContain(NoCapacity);
        }
        (await SprintOfAsync(open)).ShouldBeNull();
    }

    [Test]
    public async Task EndSprint_WhenProjectInPoints_ShouldAnswerWithoutTokens()
    {
        await StartAsync("points");
        var sprint = await AddSprintAsync("P end", -20, -7);
        await AddStoryAsync("Points end", 5, sprint);

        var preview = (await CallAsync("end_sprint", """{"project":"EMPT","sprint":"P end","to":"backlog"}""")).Structured();
        var applied = (await CallAsync("end_sprint", $$"""{"project":"EMPT","plan":"{{preview.GetProperty("plan").GetString()}}"}""")).Structured();

        foreach (var result in new[] { preview, applied })
        {
            result.GetProperty("items_points").GetDecimal().ShouldBe(5m);
            result.GetProperty("items")[0].GetProperty("estimate").ValueKind.ShouldBe(JsonValueKind.Null);
            result.TryGetProperty("items_tokens", out _).ShouldBeFalse();
            result.TryGetProperty("sprint_tokens", out _).ShouldBeFalse();
            Warnings(result).ShouldNotContain(NoCapacity);
        }
    }

    [Test]
    public async Task SprintStatus_WhenProjectInTokens_ShouldTotalAndLeaveCapacityOut()
    {
        await StartAsync("tokens");
        var sprint = await AddSprintAsync("T status", -3, 10, capacity: 8);
        await AddAsync("story", "Status open", 100_000, sprint: sprint);
        await AddAsync("story", "Status done", 30_000, sprint: sprint, state: "completed");

        var result = (await CallAsync("sprint_status", """{"project":"EMPT","sprint":"T status"}""")).Structured();

        ShouldTotal(result.GetProperty("tokens"), 130_000, 100_000, 0);
        foreach (var name in new[] { "committed", "completed", "remaining", "capacity", "velocity", "trend" })
        {
            result.GetProperty(name).ValueKind.ShouldBe(JsonValueKind.Null, name);
        }
        result.GetProperty("burndown").GetArrayLength().ShouldBe(0);
        result.GetProperty("capacity_members").GetArrayLength().ShouldBe(0);
        result.GetProperty("note").GetString().ShouldBe(NoCapacity);
        var items = result.GetProperty("states").EnumerateArray().SelectMany(s => s.GetProperty("items").EnumerateArray()).ToList();
        items.Count.ShouldBe(2);
        items.ShouldAllBe(i => i.GetProperty("points").ValueKind == JsonValueKind.Null);
        items.Select(i => i.GetProperty("estimate").GetProperty("label").GetString()).ShouldBe(["100k", "30k"], ignoreOrder: true);
    }

    [Test]
    public async Task SprintReview_WhenProjectInTokens_ShouldTotalAndLeaveCapacityOut()
    {
        await StartAsync("tokens");
        var sprint = await AddSprintAsync("T review", -20, -7, capacity: 8);
        var feature = await AddAsync("feature", "Review feature");
        await AddAsync("story", "Review open", 100_000, feature, sprint);
        await AddAsync("story", "Review done", 30_000, feature, sprint, "completed");

        var result = (await CallAsync("sprint_review", """{"project":"EMPT","sprint":"T review"}""")).Structured();

        ShouldTotal(result.GetProperty("tokens"), 130_000, 100_000, 0);
        foreach (var name in new[] { "committed", "completed", "remaining" })
        {
            result.GetProperty(name).ValueKind.ShouldBe(JsonValueKind.Null, name);
        }
        result.GetProperty("velocity").GetArrayLength().ShouldBe(0);
        result.GetProperty("note").GetString().ShouldBe(NoCapacity);
        var line = result.GetProperty("features").EnumerateArray().Single();
        line.GetProperty("points_total").ValueKind.ShouldBe(JsonValueKind.Null);
        line.GetProperty("estimate").GetProperty("label").GetString().ShouldBe("Σ130k");
        ShouldTotal(line.GetProperty("tokens"), 130_000, 100_000, 0);
        var sections = string.Join('\n', result.GetProperty("sections").EnumerateArray().Select(s => s.GetProperty("text").GetString()));
        sections.ShouldContain("130k in the sprint, 100k left.");
        sections.ShouldNotContain("points");
        sections.ShouldNotContain("Velocity");
    }

    [Test]
    public async Task ReviewBacklog_WhenStoryHasOnlyTaskEstimates_ShouldNotCallItUnestimated()
    {
        await StartAsync("tokens");
        var story = await AddAsync("story", "Summed story");
        await AddAsync("task", "Summed task", 40_000, story);
        var bare = await AddAsync("story", "Nothing there");

        var result = (await CallAsync("review_backlog", """{"project":"EMPT","top":100}""")).Structured();

        var rows = result.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("key").GetString()!);
        var summed = rows[await KeyOfAsync(story)];
        Flags(summed).ShouldNotContain("unestimated");
        summed.GetProperty("estimate").GetProperty("label").GetString().ShouldBe("Σ40k");
        summed.GetProperty("points").ValueKind.ShouldBe(JsonValueKind.Null);
        Flags(rows[await KeyOfAsync(bare)]).ShouldContain("unestimated");
        result.GetProperty("counts").GetProperty("unestimated").GetInt32().ShouldBe(rows.Values.Count(r => Flags(r).Contains("unestimated")));
    }

    [Test]
    public async Task ReviewBacklog_WhenTaskIsOver100k_ShouldFlagIt()
    {
        await StartAsync("tokens");
        var story = await AddAsync("story", "Big work");
        var big = await AddAsync("task", "Too big", 100_001, story);
        await AddAsync("task", "Just fits", 100_000, story);
        await AddAsync("task", "Big but done", 200_000, story, state: "completed");

        var result = (await CallAsync("review_backlog", """{"project":"EMPT","top":100}""")).Structured();

        var flagged = result.GetProperty("items").EnumerateArray().Where(i => Flags(i).Contains("over_100k")).ToList();
        flagged.Count.ShouldBe(1);
        result.GetProperty("examined").GetInt32().ShouldBe(result.GetProperty("items").GetArrayLength() - 1);
        flagged[0].GetProperty("key").GetString().ShouldBe(await KeyOfAsync(big));
        flagged[0].GetProperty("note").GetString().ShouldBe("Over 100k; consider splitting it.");
        flagged[0].GetProperty("estimate").GetProperty("own").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task FeatureProgress_WhenOwnEstimate_ShouldNotAddTheStories()
    {
        await StartAsync("tokens");
        var feature = await AddAsync("feature", "Own number", 500_000);
        await AddAsync("story", "Own open", 100_000, feature);
        await AddAsync("story", "Own done", 30_000, feature, state: "completed");
        await AddAsync("story", "Own bare", parent: feature);

        var result = (await CallAsync("feature_progress", $$"""{"item":"{{await KeyOfAsync(feature)}}"}""")).Structured();

        var estimate = result.GetProperty("estimate");
        estimate.GetProperty("tokens").GetInt64().ShouldBe(500_000);
        estimate.GetProperty("own").GetBoolean().ShouldBeTrue();
        result.GetProperty("points_total").ValueKind.ShouldBe(JsonValueKind.Null);
        var stories = result.GetProperty("by_type").EnumerateArray().Single();
        stories.GetProperty("points_total").ValueKind.ShouldBe(JsonValueKind.Null);
        stories.GetProperty("unestimated").GetInt32().ShouldBe(1);
        ShouldTotal(stories.GetProperty("tokens"), 130_000, 100_000, 1);
        var open = result.GetProperty("open_children").EnumerateArray().ToList();
        open.ShouldAllBe(c => c.GetProperty("points").ValueKind == JsonValueKind.Null);
        open.Select(c => c.GetProperty("estimate").GetProperty("label").GetString()).ShouldBe(["100k", "?"], ignoreOrder: true);
    }

    [TestCase("[null]")]
    [TestCase("[\"  \"]")]
    [TestCase("[\"\"]")]
    public async Task PlanSprint_WhenKeyIsBlank_ShouldRefuseNamingKeys(string keys)
    {
        await StartAsync("tokens");
        await AddSprintAsync("T blank " + keys, 1, 14);

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWritePlan), "plan_sprint", $$"""{"project":"EMPT","sprint":{{JsonSerializer.Serialize("T blank " + keys)}},"keys":{{keys}}}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe("validation");
        error.GetProperty("field").GetString().ShouldBe("keys");
    }

    [Test]
    public async Task PlanSprint_WhenKeysDifferFromThePlan_ShouldRefuseAndMoveNothing()
    {
        await StartAsync("tokens");
        var sprint = await AddSprintAsync("T differ", 1, 14);
        var a = await AddAsync("story", "Differ a", 1_000);
        var b = await AddAsync("story", "Differ b", 2_000);
        var keyA = await KeyOfAsync(a);
        var preview = (await CallAsync("plan_sprint", $$"""{"project":"EMPT","sprint":"T differ","keys":["{{keyA}}"]}""")).Structured();
        var plan = preview.GetProperty("plan").GetString();

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWritePlan), "plan_sprint", $$"""{"project":"EMPT","plan":"{{plan}}","keys":["{{keyA}}","{{await KeyOfAsync(b)}}"]}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        reply.Structured().GetProperty("error").GetProperty("field").GetString().ShouldBe("keys");
        (await SprintOfAsync(a)).ShouldBeNull();

        await CallAsync("plan_sprint", $$"""{"project":"EMPT","plan":"{{plan}}","keys":[" {{keyA.ToLowerInvariant()}} "]}""");
        (await SprintOfAsync(a)).ShouldBe(sprint);
    }

    [Test]
    public async Task PlanSprint_WhenKeyIsNotUnplannedWork_ShouldNameTheThreeTypes()
    {
        await StartAsync("tokens");
        await AddSprintAsync("T unknown", 1, 14);

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWritePlan), "plan_sprint", """{"project":"EMPT","sprint":"T unknown","keys":["EMPT-999999"]}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        reply.Structured().GetProperty("error").GetProperty("message").GetString()!.ShouldContain("story, bug or action item");
    }

    [Test]
    public async Task ReviewBacklog_WhenMoreThan100TasksAreOver100k_ShouldListTheBiggestAndCountAll()
    {
        await StartAsync("tokens");
        var story = await AddAsync("story", "Very big work");
        var smallest = await AddAsync("task", "Smallest", 100_001, story);
        var second = await AddAsync("task", "Second smallest", 100_002, story);
        var lastListed = await AddAsync("task", "Middle first", 150_000, story);
        for (var i = 0; i < 98; i++)
        {
            await AddAsync("task", $"Middle {i}", 200_000 + i, story);
        }
        var biggest = await AddAsync("task", "Biggest", 900_000, story);

        var reply = await CallAsync("review_backlog", """{"project":"EMPT","top":100}""");

        var result = reply.Structured();
        var flagged = result.GetProperty("items").EnumerateArray().Where(i => Flags(i).Contains("over_100k")).Select(i => i.GetProperty("key").GetString()).ToList();
        flagged.Count.ShouldBe(100);
        flagged[0].ShouldBe(await KeyOfAsync(biggest));
        flagged[^1].ShouldBe(await KeyOfAsync(lastListed));
        flagged.ShouldNotContain(await KeyOfAsync(second));
        flagged.ShouldNotContain(await KeyOfAsync(smallest));
        result.GetProperty("counts").GetProperty("over_100k").GetInt32().ShouldBe(102);
        reply.ResultText().ShouldContain("102 tasks under them are over 100k; the 100 biggest are listed.");
    }

    [Test]
    public async Task ReviewBacklog_WhenFeaturesNest_ShouldListAnOversizedTaskOnce()
    {
        await StartAsync("tokens");
        var top = await AddAsync("feature", "Outer shell");
        var low = await AddAsync("feature", "Inner core", parent: top);
        var story = await AddAsync("story", "Deep story", parent: low);
        var big = await AddAsync("task", "Deep big", 150_000, story);
        await AddAsync("task", "Deep done", 150_000, story, state: "completed");

        var result = (await CallAsync("review_backlog", """{"project":"EMPT","level":"features","top":100}""")).Structured();

        result.GetProperty("items").EnumerateArray().Where(i => Flags(i).Contains("over_100k")).Select(i => i.GetProperty("key").GetString())
            .ShouldBe([await KeyOfAsync(big)]);
        result.GetProperty("counts").GetProperty("over_100k").GetInt32().ShouldBe(1);
    }

    [TestCase(null)]
    [TestCase("removed")]
    public async Task FeatureProgress_WhenFeaturesNest_ShouldCountEachItemOnce(string? middleState)
    {
        await StartAsync("tokens");
        var epic = await AddAsync("epic", "Nest epic");
        var top = await AddAsync("feature", "Nest top", parent: epic);
        var above = middleState is null ? top : await AddAsync("feature", "Nest middle", parent: top, state: middleState);
        var low = await AddAsync("feature", "Nest low", parent: above);
        await AddAsync("story", "Nest story", 50_000, low);

        var result = (await CallAsync("feature_progress", $$"""{"item":"{{await KeyOfAsync(epic)}}"}""")).Structured();

        var features = result.GetProperty("by_type").EnumerateArray().Single(t => t.GetProperty("type").GetString() == "feature");
        features.GetProperty("tokens").GetProperty("total").GetInt64().ShouldBe(50_000);
    }

    private async Task StartAsync(string unit)
    {
        await ParkBacklogAsync();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = SeedIds.Projects.Empt });
        // review_backlog looks at the whole stack, parked items too: an earlier test's big Tasks would be listed again.
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = NULL WHERE project_id = @id AND type = 'task'", new { id = SeedIds.Projects.Empt });
    }

    private async Task<Guid> AddAsync(string type, string title, long? tokens = null, Guid? parent = null, Guid? sprint = null, string? state = null)
    {
        await using var connection = await OpenDatabaseAsync();
        var builder = new WorkItemBuilder(SeedIds.Projects.Empt).WithType(type).WithTitle(title);
        builder = parent is { } above ? builder.WithParent(above) : builder;
        builder = sprint is { } into ? builder.WithSprint(into) : builder;
        if (state is not null)
        {
            builder = builder.WithState(await connection.QuerySingleAsync<Guid>(
                "SELECT id FROM state WHERE project_id = @project AND type = @type AND category = @state AND archived_at IS NULL LIMIT 1",
                new { project = SeedIds.Projects.Empt, type, state }));
        }
        var id = await builder.InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = @tokens WHERE id = @id", new { tokens, id });
        return id;
    }

    private async Task<McpReply> CallAsync(string tool, string arguments)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWritePlan), tool, arguments);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply;
    }

    private static string[] Warnings(JsonElement result) => [.. result.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!)];

    private static string[] Flags(JsonElement item) => [.. item.GetProperty("flags").EnumerateArray().Select(f => f.GetString()!)];

    private static void ShouldTotal(JsonElement total, long all, long left, int unestimated)
        => (total.GetProperty("total").GetInt64(), total.GetProperty("left").GetInt64(), total.GetProperty("unestimated").GetInt32())
            .ShouldBe((all, left, unestimated));
}
