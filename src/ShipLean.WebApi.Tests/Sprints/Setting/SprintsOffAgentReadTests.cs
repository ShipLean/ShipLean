using System.Text.Json;
using Dapper;
using ShipLean.Contracts.Errors;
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

    [Test]
    public async Task FindWork_WhenSprintsOff_ShouldListBacklogReadyWork()
    {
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
        var bugs = await ReadAsync("find_work_to_pick_up", """{"project":"EMPT","type":"bug"}""");
        var epics = await ReadAsync("find_work_to_pick_up", """{"project":"EMPT","type":"epic"}""");
        var under = await ReadAsync("find_work_to_pick_up", $$"""{"project":"EMPT","parent":"{{await KeyOfAsync(feature)}}"}""");

        string[] expected = [await KeyOfAsync(story), await KeyOfAsync(bug), await KeyOfAsync(action), await KeyOfAsync(task), await KeyOfAsync(hidden)];
        string[] left = [await KeyOfAsync(epic), await KeyOfAsync(feature)];
        Keys(all).Where(key => expected.Contains(key) || left.Contains(key)).ShouldBe(expected);
        Keys(bugs).ShouldBe([await KeyOfAsync(bug)]);
        Keys(epics).ShouldBeEmpty();
        Keys(under).ShouldBe([await KeyOfAsync(story), await KeyOfAsync(task)]);
        all.GetProperty("sprint").ValueKind.ShouldBe(JsonValueKind.Null);
        all.GetProperty("open_url").GetString()!.ShouldEndWith("/p/EMPT/task-boards");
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
