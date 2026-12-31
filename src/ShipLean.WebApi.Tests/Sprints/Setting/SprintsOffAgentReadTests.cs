using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Search;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Sprint;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Sprints.Setting;

// What an agent reads in a project with sprints off: work without a sprint, no current sprint, and a refusal for a named one.
// With sprints on the same tools are covered by WorkToolsTests, the search tests and the retro tool tests.
[TestFixture]
public class SprintsOffAgentReadTests : SprintFixture
{
    private async Task SetSprintsAsync(bool enabled)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET sprints_enabled = @enabled WHERE id = @id", new { enabled, id = SeedIds.Projects.Empt });
    }

    private async Task<McpReply> ToolAsync(string tool, string arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWritePlan), tool, arguments);

    private async Task<JsonElement> ReadAsync(string tool, string arguments)
    {
        var reply = await ToolAsync(tool, arguments);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    private async Task<Guid> AddAsync(string type, string title, Guid? parent = null, Guid? sprint = null)
    {
        await using var connection = await OpenDatabaseAsync();
        var builder = new WorkItemBuilder(SeedIds.Projects.Empt).WithType(type).WithTitle(title);
        builder = parent is { } above ? builder.WithParent(above) : builder;
        return await (sprint is { } planned ? builder.WithSprint(planned) : builder).InsertAsync(connection);
    }

    [SetUp]
    public Task SprintsOn() => SetSprintsAsync(true);

    // Takes the items other tests left in EMPT out of the ready work, so a test can compare the whole list.
    private async Task ParkReadyWorkAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "UPDATE work_item SET assigned_to = @user WHERE project_id = @project AND assigned_to IS NULL",
            new { user = SeedIds.Users.Joel, project = SeedIds.Projects.Empt });
    }

    private async Task MoveToTriageAsync(Guid item)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            """
            WITH triage AS (
                INSERT INTO state (id, project_id, type, name, category, sort_order, is_intake)
                SELECT gen_random_uuid(), project_id, type, 'Triage ' || left(gen_random_uuid()::text, 8), 'proposed', 1000, true FROM work_item WHERE id = @item
                RETURNING id
            )
            UPDATE work_item SET state_id = (SELECT id FROM triage) WHERE id = @item
            """,
            new { item });
    }

    [Test]
    public async Task FindWork_WhenSprintsOff_ShouldListBacklogReadyWork()
    {
        await ParkReadyWorkAsync();
        var planned = await AddSprintAsync("Hidden planned", 30, 43);
        var epic = await AddAsync("epic", "Backlog epic");
        var feature = await AddAsync("feature", "Backlog feature", epic);
        var story = await AddAsync("story", "Backlog story", feature);
        var bug = await AddAsync("bug", "Backlog bug");
        var action = await AddAsync("action", "Backlog action");
        var task = await AddAsync("task", "Backlog task", story);
        var hidden = await AddAsync("story", "Left on a planned sprint", sprint: planned);
        await SetSprintsAsync(false);

        var all = await ReadAsync("find_work_to_pick_up", """{"project":"EMPT"}""");
        var actions = await ReadAsync("find_work_to_pick_up", """{"project":"EMPT","type":"action"}""");
        var bugs = await ReadAsync("find_work_to_pick_up", """{"project":"EMPT","type":"bug"}""");
        var epics = await ReadAsync("find_work_to_pick_up", """{"project":"EMPT","type":"epic"}""");
        var under = await ReadAsync("find_work_to_pick_up", $$"""{"project":"EMPT","parent":"{{await KeyOfAsync(feature)}}"}""");

        Keys(all).ShouldBe([await KeyOfAsync(story), await KeyOfAsync(bug), await KeyOfAsync(task), await KeyOfAsync(hidden)]);
        all.TryGetProperty("more", out _).ShouldBeFalse();
        Keys(actions).ShouldBe([await KeyOfAsync(action)]);
        Keys(bugs).ShouldBe([await KeyOfAsync(bug)]);
        Keys(epics).ShouldBeEmpty();
        Keys(under).ShouldBe([await KeyOfAsync(story), await KeyOfAsync(task)]);
        all.GetProperty("sprint").ValueKind.ShouldBe(JsonValueKind.Null);
        all.GetProperty("open_url").GetString()!.ShouldEndWith("/p/EMPT/task-boards");
    }

    [Test]
    public async Task FindWork_WhenSprintsOffAndItemIsInTriage_ShouldLeaveItOut()
    {
        await ParkReadyWorkAsync();
        var story = await AddAsync("story", "Accepted story");
        await MoveToTriageAsync(await AddAsync("story", "Waiting for a person"));
        await SetSprintsAsync(false);

        var all = await ReadAsync("find_work_to_pick_up", """{"project":"EMPT"}""");

        Keys(all).ShouldBe([await KeyOfAsync(story)]);
    }

    [Test]
    public async Task FindWork_WhenSprintsOffAndMoreThan25AreReady_ShouldListTheFirst25AndCountTheRest()
    {
        await ParkReadyWorkAsync();
        await AddAsync("action", "Unapproved action");
        await MoveToTriageAsync(await AddAsync("story", "Waiting for a person"));
        var stories = new List<string>();
        for (var i = 1; i <= 27; i++)
        {
            stories.Add(await KeyOfAsync(await AddAsync("story", $"Capped story {i}")));
        }
        await SetSprintsAsync(false);

        var reply = await ToolAsync("find_work_to_pick_up", """{"project":"EMPT"}""");

        Keys(reply.Structured()).ShouldBe(stories.Take(25));
        reply.Structured().GetProperty("more").GetInt32().ShouldBe(2);
        reply.Body.ShouldContain("2 more are ready after these: narrow with type or parent.");
    }

    [TestCase("current")]
    [TestCase("Named for find")]
    public async Task FindWork_WhenSprintsOffAndSprintNamed_ShouldRefuse(string sprint)
    {
        await SetSprintsAsync(false);

        var reply = await ToolAsync("find_work_to_pick_up", $$"""{"project":"EMPT","sprint":"{{sprint}}"}""");

        ErrorCode(reply).ShouldBe(ApiErrorCodes.SprintsDisabled);
    }

    [TestCase("search", """{"project":"EMPT","sprint":"Named for reads"}""")]
    [TestCase("search", """{"project":"EMPT","words":"anything","sprint":"Named for reads"}""")]
    [TestCase("list_retrospectives", """{"project":"EMPT","sprint":"Named for reads"}""")]
    [TestCase("export_retro_points", """{"project":"EMPT","sprint":"Named for reads"}""")]
    public async Task ReadTools_WhenSprintsOffAndSprintNamed_ShouldRefuse(string tool, string arguments)
    {
        await SetSprintsAsync(false);

        var reply = await ToolAsync(tool, arguments);

        ErrorCode(reply).ShouldBe(ApiErrorCodes.SprintsDisabled);
    }

    [TestCase("export_retro_points", "")]
    [TestCase("decide_retro_actions", "")]
    [TestCase("record_retro_analysis", ""","points":[]""")]
    public async Task RetroTools_WhenSprintsOffAndAnExistingSprintIsNamed_ShouldRefuse(string tool, string more)
    {
        var name = $"Retro {Guid.NewGuid():N}"[..14];
        await AddSprintAsync(name, -20, -7);
        await SetSprintsAsync(false);

        var reply = await ToolAsync(tool, $$"""{"project":"EMPT","sprint":"{{name}}"{{more}}}""");

        ErrorCode(reply).ShouldBe(ApiErrorCodes.SprintsDisabled);
    }

    [Test]
    public async Task DecideRetroActions_WhenSprintsAreTurnedOffAfterThePreview_ShouldRefuseTheApply()
    {
        var name = $"Retro {Guid.NewGuid():N}"[..14];
        await AddSprintAsync(name, -20, -7);
        var preview = await ReadAsync("decide_retro_actions", $$"""{"project":"EMPT","sprint":"{{name}}"}""");
        await SetSprintsAsync(false);

        var reply = await ToolAsync("decide_retro_actions", $$"""{"project":"EMPT","plan":"{{preview.GetProperty("plan").GetString()}}"}""");

        ErrorCode(reply).ShouldBe(ApiErrorCodes.SprintsDisabled);
    }

    [TestCase("search", """{"project":"EMPT","type":"story"}""")]
    [TestCase("search", """{"project":"EMPT","words":"anything"}""")]
    [TestCase("list_retrospectives", """{"project":"EMPT"}""")]
    [TestCase("export_retro_points", """{"project":"EMPT","from":"2026-01-01","to":"2026-01-31"}""")]
    public async Task ReadTools_WhenSprintsOffAndNoSprintIsNamed_ShouldAnswer(string tool, string arguments)
    {
        await SetSprintsAsync(false);

        var reply = await ToolAsync(tool, arguments);

        reply.IsToolError().ShouldBeFalse(reply.Body);
    }

    [TestCase("find_work_to_pick_up")]
    [TestCase("search")]
    [TestCase("list_retrospectives")]
    [TestCase("export_retro_points")]
    public async Task ReadTools_WhenNotAMemberAndSprintNamed_ShouldBeNotFound(string tool)
    {
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Part });
        }

        var reply = await ToolAsync(tool, """{"project":"PART","sprint":"current"}""");

        ErrorCode(reply).ShouldBe(ApiErrorCodes.NotFound);
    }

    // get_work_item's history is the record of what changed, the item's past sprint moves included.
    private static string WithoutHistory(JsonElement reply)
    {
        var node = JsonNode.Parse(reply.GetRawText())!.AsObject();
        node.Remove("history");
        return node.ToJsonString();
    }

    [Test]
    public async Task AgentReads_WhenSprintsOff_ShouldNameNoSprintOnAnItem()
    {
        const string sprintName = "Left behind";
        var planned = await AddSprintAsync(sprintName, 30, 43);
        var feature = await AddAsync("feature", "Halyard feature");
        var story = await AddAsync("story", "Halyard story", feature, planned);
        var featureKey = await KeyOfAsync(feature);
        var storyKey = await KeyOfAsync(story);
        (string Tool, string Arguments)[] calls =
        [
            ("get_work_item", $$"""{"key":"{{storyKey}}"}"""),
            ("search", """{"project":"EMPT","type":"story"}"""),
            ("search", """{"project":"EMPT","words":"halyard"}"""),
            ("feature_progress", $$"""{"item":"{{featureKey}}"}"""),
        ];
        await using (var connection = await OpenDatabaseAsync())
        {
            await new SearchDocBuilder(SeedIds.Projects.Empt, SearchSourceKind.Item, story, SearchField.Title, "Halyard story").WithWorkItem(story).InsertAsync(connection);
        }

        var on = new List<string>();
        foreach (var (tool, arguments) in calls)
        {
            on.Add(WithoutHistory(await ReadAsync(tool, arguments)));
        }
        await SetSprintsAsync(false);
        var off = new List<string>();
        foreach (var (tool, arguments) in calls)
        {
            off.Add(WithoutHistory(await ReadAsync(tool, arguments)));
        }

        on.ShouldAllBe(reply => reply.Contains(sprintName));
        off.ShouldAllBe(reply => reply.Contains(storyKey) && !reply.Contains(sprintName));
    }

    [Test]
    public async Task ListProjects_WhenSprintsOff_ShouldNameNoCurrentSprint()
    {
        await AddSprintAsync("Running but hidden", -1, 5);
        var on = await ReadAsync("list_projects", """{"project":"EMPT"}""");
        await SetSprintsAsync(false);

        var off = await ReadAsync("list_projects", """{"project":"EMPT"}""");

        Project(on).TryGetProperty("current_sprint", out _).ShouldBeTrue();
        on.GetProperty("open_url").GetString()!.ShouldEndWith("/p/EMPT/sprints");
        Project(off).TryGetProperty("current_sprint", out _).ShouldBeFalse();
        off.GetProperty("open_url").GetString()!.ShouldEndWith("/p/EMPT/task-boards");

        static JsonElement Project(JsonElement result) => result.GetProperty("projects").EnumerateArray().Single();
    }
}
