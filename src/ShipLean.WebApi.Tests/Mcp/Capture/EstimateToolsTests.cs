using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using ShipLean.Contracts;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Search;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Mcp.Capture;

// The item tools take and give estimates (SHIP-177 contract C8). Each test has a project of its own.
[TestFixture]
public class EstimateToolsTests : McpFixture
{
    private const string SendAnEstimate = "This project estimates in tokens. Send an estimate, such as 60k.";
    private const string SendPoints = "This project estimates in story points. Send points.";
    private const string NotAnEstimate = "An estimate is a number of tokens, such as 60k or 1.5m.";

    protected override bool WithProbeTools => false;

    [Test]
    public async Task Refine_WhenEstimateIs60k_ShouldStore60000()
    {
        var project = await ProjectAsync();
        var (id, key) = await ItemAsync(project, "story");

        var set = await OkAsync("refine_work_item", new { item = key, estimate = "60k" });

        (await StoredAsync(id)).ShouldBe(60_000);
        Estimate(set).ShouldBe((60_000, "60k", true, 0));

        var cleared = await OkAsync("refine_work_item", new { item = key, estimate = "" });

        (await StoredAsync(id)).ShouldBeNull();
        Estimate(cleared).ShouldBe((null, "?", false, 0));
    }

    [Test]
    public async Task Refine_WhenEstimateIsWords_ShouldRefuse()
    {
        var project = await ProjectAsync();
        var (id, key) = await ItemAsync(project, "story", estimate: 10);

        var error = await ErrorAsync("refine_work_item", new { item = key, estimate = "quite big" });

        error.ShouldBe(("validation", "estimate", NotAnEstimate));
        (await StoredAsync(id)).ShouldBe(10);
    }

    [Test]
    public async Task Refine_WhenPointsSentInTokenProject_ShouldSayToSendAnEstimate()
    {
        var project = await ProjectAsync();
        var (_, key) = await ItemAsync(project, "story");

        var error = await ErrorAsync("refine_work_item", new { item = key, points = 5 });

        error.Message.ShouldBe(SendAnEstimate);
    }

    [Test]
    public async Task Refine_WhenPointsProject_ShouldGivePointsAndNoEstimate()
    {
        var project = await ProjectAsync(tokens: false);
        var (_, key) = await ItemAsync(project, "story");

        await OkAsync("refine_work_item", new { item = key, points = 5 });
        var item = await OkAsync("get_work_item", new { key });

        item.GetProperty("points").GetDecimal().ShouldBe(5m);
        NoEstimate(item);
    }

    [Test]
    public async Task Refine_WhenEstimateChangedSinceRead_ShouldNameItInShortForm()
    {
        var project = await ProjectAsync();
        var (_, key) = await ItemAsync(project, "story");
        await OkAsync("refine_work_item", new { item = key, estimate = "60000" });

        var error = await ErrorAsync("refine_work_item", new { item = key, estimate = "1m", expected_revision = 1 });

        error.Message.ShouldContain("estimateTokens to 60k");
    }

    [Test]
    public async Task BreakDown_WhenChildrenHaveEstimates_ShouldAddUpOnTheParent()
    {
        var project = await ProjectAsync();
        var (_, key) = await ItemAsync(project, "story");

        var created = await OkAsync("break_down", new { parent = key, children = new object[] { new { title = "One", estimate = "500k" }, new { title = "Two", estimate = "90k" }, new { title = "Three" } } });
        var parent = await OkAsync("get_work_item", new { key });

        created.GetProperty("items").EnumerateArray().Select(i => Estimate(i).Label).ShouldBe(["500k", "90k", "?"]);
        Estimate(parent).ShouldBe((590_000, "Σ590k", false, 1));
    }

    [Test]
    public async Task BreakDown_WhenEstimateIsWords_ShouldRefuseAndCreateNothing()
    {
        var project = await ProjectAsync();
        var (_, key) = await ItemAsync(project, "story");

        var error = await ErrorAsync("break_down", new { parent = key, children = new object[] { new { title = "One", estimate = "1,5k" } } });

        error.ShouldBe(("validation", "children[0].estimate", NotAnEstimate));
        (await OkAsync("get_work_item", new { key })).GetProperty("children").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Capture_WhenEstimatesGiven_ShouldPreviewAndCreateThem()
    {
        var project = await ProjectAsync();
        var items = new object[] { new { type = "story", title = "One", estimate = "1.5m" }, new { type = "story", title = "Two" } };

        var preview = await OkAsync("capture_work", new { project = project.Key, items });
        var created = await OkAsync("capture_work", new { project = project.Key, plan = preview.GetProperty("plan").GetString() });

        preview.GetProperty("items").EnumerateArray().Select(i => Estimate(i).Label).ShouldBe(["1.5m", "?"]);
        preview.GetProperty("items").EnumerateArray().ShouldAllBe(i => IsNull(i, "points"));
        created.GetProperty("items").EnumerateArray().Select(i => Estimate(i).Label).ShouldBe(["1.5m", "?"]);
    }

    [Test]
    public async Task Capture_WhenPointsProject_ShouldPreviewPointsAndNoEstimate()
    {
        var project = await ProjectAsync(tokens: false);
        var items = new object[] { new { type = "story", title = "One", points = 3 }, new { type = "story", title = "Two" } };

        var preview = await OkAsync("capture_work", new { project = project.Key, items });

        var first = preview.GetProperty("items")[0];
        first.GetProperty("points").GetDecimal().ShouldBe(3m);
        NoEstimate(first);
    }

    [Test]
    public async Task UpdateProgress_WhenEstimateGiven_ShouldStoreAndGiveIt()
    {
        var project = await ProjectAsync();
        var (id, key) = await ItemAsync(project, "story");

        var result = await OkAsync("update_progress", new { item = key, estimate = "12.4k" });

        (await StoredAsync(id)).ShouldBe(12_400);
        Estimate(result).ShouldBe((12_400, "12.4k", true, 0));
        IsNull(result, "points").ShouldBeTrue();
    }

    [Test]
    public async Task GetWorkItem_WhenSumOfChildren_ShouldSaySo()
    {
        var project = await ProjectAsync();
        var (parent, key) = await ItemAsync(project, "story", points: 8);
        await ItemAsync(project, "task", parent, 500_000);
        await ItemAsync(project, "task", parent, 90_000);
        await ItemAsync(project, "task", parent);

        var item = await OkAsync("get_work_item", new { key });

        Estimate(item).ShouldBe((590_000, "Σ590k", false, 1));
        IsNull(item, "points").ShouldBeTrue();
        item.GetProperty("children").EnumerateArray().Select(c => Estimate(c).Label).ShouldBe(["500k", "90k", "?"], ignoreOrder: true);
    }

    [Test]
    public async Task Changes_WhenEstimateChanged_ShouldReadInShortForm()
    {
        var project = await ProjectAsync();
        var (_, key) = await ItemAsync(project, "story");
        await OkAsync("refine_work_item", new { item = key, estimate = "60000" });

        var item = await OkAsync("get_work_item", new { key });
        var changed = await OkAsync("whats_changed_since", new { project = project.Key, since = "2000-01-01", mine = false });

        var change = item.GetProperty("history").EnumerateArray().SelectMany(h => h.GetProperty("changes").EnumerateArray())
            .Single(c => c.GetProperty("field").GetString() == "estimateTokens");
        change.GetProperty("to").GetString().ShouldBe("60k");
        changed.GetRawText().ShouldContain("estimateTokens: none -\\u003E 60k");
    }

    [TestCase("zebra")]
    [TestCase(null)]
    public async Task Search_WhenProjectInTokens_ShouldGiveEstimatesAndNoPoints(string? words)
    {
        var project = await ProjectAsync();
        await ItemAsync(project, "story", estimate: 60_000, points: 5, title: "Zebra crossing");

        var found = await OkAsync("search", new { project = project.Key, words, type = "story" });

        var match = found.GetProperty("matches").EnumerateArray().Single(m => m.GetProperty("kind").GetString() == "item");
        Estimate(match).ShouldBe((60_000, "60k", true, 0));
        IsNull(match, "points").ShouldBeTrue();
    }

    [Test]
    public async Task Search_WhenAcrossProjects_ShouldAnswerEachInItsOwnUnit()
    {
        var tokens = await ProjectAsync();
        var points = await ProjectAsync(tokens: false);
        await ItemAsync(tokens, "story", estimate: 60_000, title: "Quokka in tokens");
        await ItemAsync(points, "story", points: 5, title: "Quokka in points");

        var found = await OkAsync("search", new { words = "quokka" });

        var matches = found.GetProperty("matches").EnumerateArray().ToDictionary(m => m.GetProperty("project").GetString()!);
        Estimate(matches[tokens.Key]).Label.ShouldBe("60k");
        NoEstimate(matches[points.Key]);
        matches[points.Key].GetProperty("points").GetDecimal().ShouldBe(5m);
    }

    [Test]
    public async Task Ready_WhenProjectInTokens_ShouldGiveEstimatesAndNoPoints()
    {
        var project = await ProjectAsync();
        var sprint = Guid.NewGuid();
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync(
                "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@sprint, @id, 'Estimate Sprint', DATE '2000-01-01', DATE '2099-12-31')",
                new { sprint, id = project.Id });
        }
        await ItemAsync(project, "story", estimate: 60_000, points: 5, sprint: sprint);

        var ready = await OkAsync("find_work_to_pick_up", new { project = project.Key, sprint = "Estimate Sprint" });

        var item = ready.GetProperty("items").EnumerateArray().Single();
        Estimate(item).ShouldBe((60_000, "60k", true, 0));
        IsNull(item, "points").ShouldBeTrue();
    }

    [TestCase("break_down", """{"parent":"SHIP-1","children":[{"title":"One","estimate":"60k"},{"title":"Two","estimate":60000}]}""", "children[1].estimate", "`children[1].estimate` must be string, not a number.")]
    [TestCase("break_down", """{"parent":"SHIP-1","children":[{"title":"One","Estimate":true}]}""", "children[0].Estimate", "`children[0].Estimate` must be string, not a boolean.")]
    [TestCase("capture_work", """{"items":[{"type":"story","title":7,"estimate":false}]}""", "items[0].title", "`items[0].title` must be string, not a number. `items[0].estimate` must be string, not a boolean.")]
    [TestCase("capture_plan", """{"feature":{"title":"F"},"stories":[{"title":"S","tasks":[{"title":"T"},{"title":5}]}]}""", "stories[0].tasks[1].title", "`stories[0].tasks[1].title` must be string, not a number.")]
    public async Task ListElement_WhenPropertyHasTheWrongType_ShouldNameIt(string tool, string arguments, string field, string message)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), tool, arguments);

        var error = reply.Structured().GetProperty("error");
        (error.GetProperty("code").GetString(), error.GetProperty("field").GetString(), error.GetProperty("message").GetString())
            .ShouldBe(("validation", field, message));
    }

    [Test]
    public async Task ListElement_WhenManyHaveTheWrongType_ShouldNameTheFirstTenAndCountTheRest()
    {
        var items = Enumerable.Range(0, 25).Select(_ => new { type = "story", title = "One", estimate = 60_000 });

        var reply = await ToolAsync("capture_work", new { items });

        var message = reply.Structured().GetProperty("error").GetProperty("message").GetString().ShouldNotBeNull();
        message.ShouldContain("`items[9].estimate`");
        message.ShouldNotContain("`items[10].estimate`");
        message.ShouldEndWith("15 more values have the wrong type.");
    }

    [Test]
    public async Task ListElement_WhenPayloadPropertyHasTheWrongType_ShouldNameIt()
    {
        var token = await TokenAsync(TestUser.Joel, ReadWrite);
        var asked = (await CallToolAsync(token, "create_payload_upload", """{"tool":"capture_work"}""")).Structured();
        using var put = await Client.PutAsync(new Uri(asked.GetProperty("upload_url").GetString()!).AbsolutePath,
            new ByteArrayContent("""{"items":[{"type":"story","title":"One","estimate":60000}]}"""u8.ToArray()));
        put.EnsureSuccessStatusCode();

        var reply = await CallToolAsync(token, "capture_work", JsonSerializer.Serialize(new { payload = asked.GetProperty("payload").GetString() }));

        var error = reply.Structured().GetProperty("error");
        (error.GetProperty("code").GetString(), error.GetProperty("field").GetString()).ShouldBe(("validation", "items[0].estimate"));
    }

    [TestCase(true, "points", "estimate", "Send an estimate, such as 60k")]
    [TestCase(false, "estimate", "points", "Send points")]
    public async Task Capture_WhenPreviewCarriesTheOtherUnit_ShouldSaySoInANotice(bool tokens, string wrong, string right, string instead)
    {
        var project = await ProjectAsync(tokens);
        var bad = new JsonObject { ["type"] = "story", ["title"] = "Bad", [wrong] = wrong == "points" ? 3 : "60k" };
        var good = new JsonObject { ["type"] = "story", ["title"] = "Good", [right] = right == "points" ? 3 : "60k" };

        var reply = await ToolAsync("capture_work", new { project = project.Key, items = new[] { good, bad } });

        var notice = reply.Structured().GetProperty("notices").EnumerateArray().Single().GetString()!;
        notice.ShouldContain("items[1]");
        notice.ShouldNotContain("items[0]");
        notice.ShouldContain(instead);
        reply.ResultText().ShouldContain(notice);
        reply.ResultText().ShouldNotContain("`plan` value");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task UpdateProgress_WhenOtherUnitMatchesTheStoredValue_ShouldStillRefuse(bool tokens)
    {
        var project = await ProjectAsync(tokens);
        var (_, key) = await ItemAsync(project, "story", estimate: 60_000, points: 5);

        var error = await ErrorAsync("update_progress", tokens ? new { item = key, points = 5 } : new { item = key, estimate = "60k" } as object);

        error.Message.ShouldBe(tokens ? SendAnEstimate : SendPoints);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task UpdateProgress_WhenValueIsAlreadyStored_ShouldChangeNothing(bool tokens)
    {
        var project = await ProjectAsync(tokens);
        var (_, key) = await ItemAsync(project, "story", estimate: 60_000, points: 5);
        var before = (await OkAsync("get_work_item", new { key })).GetProperty("revision").GetInt32();

        var result = await OkAsync("update_progress", tokens ? new { item = key, estimate = "60k" } : new { item = key, points = 5 } as object);

        result.GetProperty("revision").GetInt32().ShouldBe(before);
    }

    [TestCase("refine_work_item")]
    [TestCase("update_progress")]
    [TestCase("break_down")]
    [TestCase("capture_work")]
    public async Task Estimate_WhenPointsProject_ShouldNameTheEstimateArgument(string tool)
    {
        var project = await ProjectAsync(tokens: false);
        var (_, key) = await ItemAsync(project, "story");
        object arguments = tool switch
        {
            "break_down" => new { parent = key, children = new[] { new { title = "One", estimate = "60k" } } },
            "capture_work" => new { project = project.Key, items = new[] { new { type = "story", title = "One", estimate = "60k" } } },
            _ => new { item = key, estimate = "60k" },
        };

        var error = await ErrorAsync(tool, arguments);

        error.ShouldBe(("validation", "estimate", SendPoints));
    }

    private static bool IsNull(JsonElement result, string name)
        => !result.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null;

    // The result was drawn (it has a key or a title) and says nothing about tokens.
    private static void NoEstimate(JsonElement result)
    {
        (result.TryGetProperty("key", out _) || result.TryGetProperty("title", out _)).ShouldBeTrue();
        IsNull(result, "estimate").ShouldBeTrue();
    }

    private static (long? Tokens, string Label, bool Own, int Unestimated) Estimate(JsonElement result)
    {
        var estimate = result.GetProperty("estimate");
        // Some tools leave a null out of their JSON.
        return (IsNull(estimate, "tokens") ? null : estimate.GetProperty("tokens").GetInt64(), estimate.GetProperty("label").GetString()!,
            estimate.GetProperty("own").GetBoolean(), estimate.GetProperty("unestimated").GetInt32());
    }

    private async Task<McpReply> ToolAsync(string tool, object arguments)
    {
        var json = JsonSerializer.SerializeToNode(arguments)!.AsObject();
        foreach (var name in json.Where(p => p.Value is null).Select(p => p.Key).ToList())
        {
            json.Remove(name);
        }

        return await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), tool, json.ToJsonString());
    }

    private async Task<JsonElement> OkAsync(string tool, object arguments)
    {
        var reply = await ToolAsync(tool, arguments);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    private async Task<(string Code, string? Field, string Message)> ErrorAsync(string tool, object arguments)
    {
        var reply = await ToolAsync(tool, arguments);
        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.TryGetProperty("field", out var field) ? field.GetString() : null, error.GetProperty("message").GetString()!);
    }

    private async Task<ArrangedProject> ProjectAsync(bool tokens = true)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Member));
        if (tokens)
        {
            await connection.ExecuteAsync("UPDATE project SET estimate_unit = 'tokens' WHERE id = @Id", new { project.Id });
        }

        return project;
    }

    private async Task<(Guid Id, string Key)> ItemAsync(
        ArrangedProject project, string type, Guid? parent = null, long? estimate = null, decimal? points = null, Guid? sprint = null, string title = "Work")
    {
        await using var connection = await OpenDatabaseAsync();
        var builder = new WorkItemBuilder(project.Id).WithType(type).WithTitle(title)
            .WithState(project.State(Enum.Parse<WorkItemTypeId>(type, true), "New"));
        if (parent is { } under)
        {
            builder.WithParent(under);
        }
        if (points is { } value)
        {
            builder.WithPoints(value);
        }
        if (sprint is { } inSprint)
        {
            builder.WithSprint(inSprint);
        }

        var id = await builder.InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = @estimate WHERE id = @id", new { id, estimate });
        await new SearchDocBuilder(project.Id, SearchSourceKind.Item, id, SearchField.Title, title).WithWorkItem(id).InsertAsync(connection);
        return (id, await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }));
    }

    private async Task<long?> StoredAsync(Guid id)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<long?>("SELECT estimate_tokens FROM work_item WHERE id = @id", new { id });
    }
}
