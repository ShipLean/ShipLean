using System.Net;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.WebApi.Tests.Mcp.Retros;
using ShipLean.WebApi.Tests.Mcp.Sprint;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.Retros.Analysis;

namespace ShipLean.WebApi.Tests.Sprints.Setting;

// What a project with sprints off refuses: the sprint tools and the sprint write routes. The same writes go through with sprints on.
[TestFixture]
public class SprintsOffWriteTests : SprintFixture
{
    private readonly UploadUrlPrompt _prompt = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        DemoRunCalls.UseNamedDataAndUrlPrompt(services, _prompt);
    };

    private async Task SetSprintsAsync(Guid projectId, bool enabled)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET sprints_enabled = @enabled WHERE id = @projectId", new { enabled, projectId });
    }

    private async Task<T> ScalarAsync<T>(string sql, object parameters)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<T>(sql, parameters);
    }

    private async Task<McpReply> ToolAsync(string tool, string arguments)
        => await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWritePlan), tool, arguments);

    private Task<HttpResponseMessage> SendAsync(string method, string path, string? body)
    {
        var api = Api.ActingAs(TestUser.Joel);
        var json = body is null ? (object?)null : JsonSerializer.Deserialize<JsonElement>(body);
        return method switch
        {
            "POST" => api.PostJsonAsync(path, json),
            "PATCH" => api.PatchJsonAsync(path, json),
            "PUT" => api.PutJsonAsync(path, json),
            "DELETE" => api.DeleteAsync(path),
            _ => api.GetAsync(path),
        };
    }

    [TestCase("plan_sprint", """{"project":"EMPT"}""")]
    [TestCase("end_sprint", """{"project":"EMPT"}""")]
    [TestCase("create_sprint", """{"project":"EMPT"}""")]
    [TestCase("create_sprint_demo", """{"project":"EMPT"}""")]
    [TestCase("move_to_sprint", """{"items_to_move":[{"item":"KEY"}],"sprint":"backlog"}""")]
    [TestCase("sprint_review", """{"project":"EMPT"}""")]
    [TestCase("sprint_status", """{"project":"EMPT"}""")]
    public async Task SprintTools_WhenSprintsOff_ShouldRefuseWithSprintsDisabled(string tool, string arguments)
    {
        var sprint = await AddSprintAsync($"Off {tool}", -1, 5);
        var story = await AddStoryAsync($"Story for {tool}", 3, sprint);
        await SetSprintsAsync(SeedIds.Projects.Empt, false);
        var listed = await PostAsync(await TokenAsync(TestUser.Joel, ReadWritePlan), """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""");

        var reply = await ToolAsync(tool, arguments.Replace("KEY", await KeyOfAsync(story), StringComparison.Ordinal));

        ErrorCode(reply).ShouldBe(ApiErrorCodes.SprintsDisabled);
        (await SprintOfAsync(story)).ShouldBe(sprint);
        listed.Body.ShouldContain($"\"{tool}\"");
    }

    [Test]
    public async Task CreateSprintDemo_WhenSprintsOff_ShouldPointAtTheFeatureDemoTool()
    {
        await SetSprintsAsync(SeedIds.Projects.Empt, false);

        var reply = await ToolAsync("create_sprint_demo", """{"project":"EMPT"}""");

        reply.ResultText().ShouldContain("create_feature_demo with a Feature's key");
    }

    private static readonly TestCaseData[] _sprintWriteRoutes =
    [
        new("POST", "api/projects/PROJECT/sprints", """{"name":"Refused","startDate":"2090-01-01","endDate":"2090-01-14","goal":""}"""),
        new("PATCH", "api/sprints/SPRINT", """{"goal":"Refused"}"""),
        new("DELETE", "api/sprints/SPRINT", null),
        new("PUT", "api/sprints/SPRINT/capacity", """{"members":[]}"""),
        new("POST", "api/sprints/SPRINT/rollover", """{"moves":[]}"""),
        new("PUT", "api/projects/PROJECT/forecast", """{"velocityOverride":7}"""),
        new("POST", "api/sprints/SPRINT/demo", null),
        new("POST", "api/sprints/SPRINT/demo/youtube/retry", null),
    ];

    [TestCaseSource(nameof(_sprintWriteRoutes))]
    public async Task SprintHttpWrites_WhenSprintsOff_ShouldRefuseWithSprintsDisabled(string method, string path, string? body)
    {
        var sprint = await AddSprintAsync($"Http {Guid.NewGuid():N}", -10, -1);
        await SetSprintsAsync(SeedIds.Projects.Empt, false);

        using var response = await SendAsync(method, path.Replace("PROJECT", $"{SeedIds.Projects.Empt}", StringComparison.Ordinal).Replace("SPRINT", $"{sprint}", StringComparison.Ordinal), body);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.SprintsDisabled);
    }

    [TestCase("api/sprints/SPRINT/capacity")]
    [TestCase("api/sprints/SPRINT/rollover")]
    [TestCase("api/sprints/SPRINT/demo")]
    public async Task SprintReads_WhenSprintsOff_ShouldStillAnswer(string path)
    {
        var sprint = await AddSprintAsync($"Read {Guid.NewGuid():N}", -10, -1);
        await SetSprintsAsync(SeedIds.Projects.Empt, false);

        using var response = await SendAsync("GET", path.Replace("SPRINT", $"{sprint}", StringComparison.Ordinal), null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCaseSource(nameof(_sprintWriteRoutes))]
    public async Task SprintHttpWrites_WhenNotAMember_ShouldBeNotFound(string method, string path, string? body)
    {
        var sprint = Guid.NewGuid();
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync(
                "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@sprint, @project, @name, @start, @end)",
                new { sprint, project = SeedIds.Projects.Part, name = $"Theirs {sprint:N}", start = Today.AddDays(-10), end = Today.AddDays(-1) });
        }
        await SetSprintsAsync(SeedIds.Projects.Part, false);

        using var response = await SendAsync(method, path.Replace("PROJECT", $"{SeedIds.Projects.Part}", StringComparison.Ordinal).Replace("SPRINT", $"{sprint}", StringComparison.Ordinal), body);

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task MoveToSprint_WhenSprintsOffAndMovingToTheBacklog_ShouldSayTheItemNeedsNoMove()
    {
        var story = await AddStoryAsync("Nowhere to move", 3);
        await SetSprintsAsync(SeedIds.Projects.Empt, false);

        var reply = await ToolAsync("move_to_sprint", $$"""{"items_to_move":[{"item":"{{await KeyOfAsync(story)}}"}],"sprint":"backlog"}""");

        ErrorCode(reply).ShouldBe(ApiErrorCodes.SprintsDisabled);
        reply.ResultText().ShouldContain("needs no move");
    }

    // "current" with no sprint running would otherwise answer not_found, and a named sprint would preview and only fail on apply.
    [TestCase("Named for capture")]
    [TestCase("current")]
    public async Task CaptureWork_WhenSprintsOffAndAPreviewNamesASprint_ShouldBeRefused(string sprint)
    {
        var name = sprint == "current" ? "Not named by the preview" : sprint;
        await AddSprintAsync(name, 500, 505);
        await SetSprintsAsync(SeedIds.Projects.Empt, false);

        var reply = await ToolAsync("capture_work", $$"""{"project":"EMPT","items":[{"type":"story","title":"No sprint"},{"type":"story","title":"Planned","sprint":"{{sprint}}"}]}""");

        ErrorCode(reply).ShouldBe(ApiErrorCodes.SprintsDisabled);
    }

    [TestCase("")]
    [TestCase(",\"sprint\":\"none\"")]
    public async Task CaptureWork_WhenSprintsOffAndNoSprintIsNamed_ShouldCreateTheItem(string sprint)
    {
        await SetSprintsAsync(SeedIds.Projects.Empt, false);

        var reply = await ToolAsync("capture_work", $$"""{"project":"EMPT","items":[{"type":"story","title":"Captured with sprints off"{{sprint}}}]}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
    }

    [Test]
    public async Task BreakDown_WhenSprintsOffAndParentHasASprint_ShouldSucceed()
    {
        var sprint = await AddSprintAsync("Broken down off", -1, 5);
        var story = await AddStoryAsync("Old sprint story", 3, sprint);
        await SetSprintsAsync(SeedIds.Projects.Empt, false);

        var reply = await ToolAsync("break_down", $$"""{"parent":"{{await KeyOfAsync(story)}}","children":[{"title":"First child"},{"title":"Second child"}]}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        (await ScalarAsync<int>("SELECT count(*)::int FROM work_item WHERE parent_id = @story AND sprint_id IS NULL", new { story })).ShouldBe(2);
    }

    [Test]
    public async Task LastSprintDemo_WhenItsAnalysisIsSavedWithSprintsOff_ShouldStart()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, sprintId, sprintName) = await DemoRunCalls.ArrangeAsync(database, Api, analysed: false);
        using var asked = await DemoRunCalls.ButtonAsync(Api, sprintId);
        asked.EnsureSuccessStatusCode();
        await SetSprintsAsync(project.Id, false);
        var key = await database.QuerySingleAsync<string>("SELECT key FROM project WHERE id = @id", new { id = project.Id });
        object Arguments(string? plan) => new
        {
            project = key, sprint = sprintName, embedding_model = "e5-test", rewrite_model = "writer-test", report_markdown = "# Report",
            points = Array.Empty<object>(), patterns = Array.Empty<object>(), fixes = Array.Empty<object>(), plan,
        };
        var preview = await ToolAsync("record_retro_analysis", RetroAnalysisRecordTests.WithBriefs(Arguments(null)));
        preview.IsToolError().ShouldBeFalse(preview.Body);

        var applied = await ToolAsync("record_retro_analysis", RetroAnalysisRecordTests.WithBriefs(Arguments(preview.Structured().GetProperty("plan").GetString())));

        applied.IsToolError().ShouldBeFalse(applied.Body);
        var item = (await DemoRunCalls.ItemOfAsync(database, sprintId)).ShouldNotBeNull();
        (await database.ExecuteScalarAsync<int>("SELECT count(*)::int FROM agent_session WHERE work_item_id = @item", new { item })).ShouldBe(1);
    }

    [Test]
    public async Task SprintWrites_WhenSprintsOn_ShouldBeUnchanged()
    {
        await SetSprintsAsync(SeedIds.Projects.Empt, true);
        var sprint = await AddSprintAsync("On", 400, 405);
        var story = await AddStoryAsync("On story", 3);
        var key = await KeyOfAsync(story);
        var refused = new List<string>();
        foreach (var (method, path, body) in new (string, string, string?)[]
        {
            ("POST", $"api/projects/{SeedIds.Projects.Empt}/sprints", """{"name":"Allowed","startDate":"2092-01-01","endDate":"2092-01-14","goal":""}"""),
            ("PATCH", $"api/sprints/{sprint}", """{"goal":"Allowed"}"""),
            ("PUT", $"api/sprints/{sprint}/capacity", """{"members":[]}"""),
            ("PUT", $"api/projects/{SeedIds.Projects.Empt}/forecast", """{"velocityOverride":null}"""),
        })
        {
            using var response = await SendAsync(method, path, body);
            if (!response.IsSuccessStatusCode)
            {
                refused.Add($"{method} {path}: {await response.Content.ReadAsStringAsync()}");
            }
        }

        var moved = await ToolAsync("move_to_sprint", $$"""{"items_to_move":[{"item":"{{key}}"}],"sprint":"On"}""");
        var broken = await ToolAsync("break_down", $$"""{"parent":"{{key}}","children":[{"title":"Child of a planned story"}]}""");
        var status = await ToolAsync("sprint_status", """{"project":"EMPT","sprint":"On"}""");

        refused.ShouldBeEmpty();
        moved.IsToolError().ShouldBeFalse(moved.Body);
        broken.IsToolError().ShouldBeFalse(broken.Body);
        status.IsToolError().ShouldBeFalse(status.Body);
        (await SprintOfAsync(story)).ShouldBe(sprint);
        (await ScalarAsync<Guid?>("SELECT sprint_id FROM work_item WHERE parent_id = @story", new { story })).ShouldBe(sprint);
    }
}
