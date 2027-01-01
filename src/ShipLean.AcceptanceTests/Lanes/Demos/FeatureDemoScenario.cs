using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Mcp;

namespace ShipLean.AcceptanceTests.Lanes.Demos;

// What the Feature demo journeys share. Priya, a member and not an admin, is the person in the browser. Joel, the admin, sets up in a
// context of his own: a project with sprints off for each test, with an agent connection, so the tests share nothing and each runs alone.
// The agent is played through the connection's own callback token, the upload link and the MCP tools.
public abstract class FeatureDemoScenario : SeededAcceptanceTest
{
    protected const string TopTitle = "Guest checkout";

    protected const string ChildTitle = "Express payment";

    private static readonly Dictionary<string, string> ClientHeaders = new() { [ClientHeader.Name] = "acceptance-test" };

    private static readonly string FixturePath = Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DemoFixtures", "demo-fixture.mp4");

    private IBrowserContext? _admin;

    protected override TestUser SignedInAs => TestUser.Priya;

    [OneTimeTearDown]
    public async Task CloseTheAdminContextAsync()
    {
        if (_admin is not null)
        {
            await _admin.CloseAsync();
        }
    }

    protected async Task<IBrowserContext> AdminAsync()
    {
        if (_admin is not null)
        {
            return _admin;
        }

        // Kept only once signed in, so a failed login fails this test and the next one signs in afresh.
        var admin = await Page.Context.Browser!.NewContextAsync(new() { BaseURL = BaseUrl });
        try
        {
            await SendAsync(admin, "POST", "/api/auth/login", new { email = TestUser.Joel.Email, password = TestUser.Joel.Password });
        }
        catch
        {
            await admin.CloseAsync();
            throw;
        }

        _admin = admin;
        return _admin;
    }

    // A new project with sprints off, Priya a member, on an agent connection with a repository. In it: a Feature with one closed story,
    // a Feature under it with one closed story, and the child closed. The top Feature is finished too unless the test does that itself.
    protected async Task<DemoWorld> ArrangeAsync(string projectKey, bool finishTop = true)
    {
        var admin = await AdminAsync();
        var connection = await SendAsync(admin, "POST", "/api/instance/agent-connections", new { name = $"Relay {projectKey}", receiverUrl = "https://relay.example.com/hook" });
        var instance = (await SendAsync(admin, "GET", "/api/instance/settings"))!;
        instance["baseUrl"] = BaseUrl;
        await SendAsync(admin, "PUT", "/api/instance/settings", instance);

        var created = await SendAsync(admin, "POST", "/api/projects", new
        {
            name = $"Shop {projectKey}", key = projectKey, memberEmails = new[] { TestUser.Priya.Email }, workingDays = new[] { 1, 2, 3, 4, 5 }, sprintsEnabled = false,
        });
        var projectId = created!["id"]!.GetValue<Guid>();
        await SaveAgentSettingsAsync(admin, projectId, connection!["connection"]!["id"]!.GetValue<Guid>());

        var top = await CreateAsync(projectId, "feature", TopTitle);
        var child = await CreateAsync(projectId, "feature", ChildTitle, top.Id);
        var topStory = await CreateAsync(projectId, "story", "Pay with only an email address", top.Id);
        var childStory = await CreateAsync(projectId, "story", "Pay with a phone wallet", child.Id);
        await MoveAsync(projectId, topStory, "completed");
        await MoveAsync(projectId, childStory, "completed");
        await MoveAsync(projectId, child, "completed");
        if (finishTop)
        {
            await FinishAsync(projectId, top);
        }

        return new DemoWorld(projectId, projectKey, top, child, topStory, childStory, connection["callbackToken"]!.GetValue<string>());
    }

    // ArrangeAsync, then a demo asked for with the button's own request, analysed, filmed and delivered.
    protected async Task<DemoWorld> ArrangeReadyAsync(string projectKey)
    {
        var world = await ArrangeAsync(projectKey);
        await SendAsync(Page.Context, "POST", DemoPath(world));
        await AnalyseAsync(world);
        await DeliverAsync(world, "First cut.");
        return world;
    }

    // A screen mock-up on the Feature, a picture of one pixel: it puts the Feature on Design > Mock-ups.
    protected async Task AddMockupAsync(DemoItem feature)
    {
        var form = Page.Context.APIRequest.CreateFormData();
        form.Set("file", new FilePayload
        {
            Name = "checkout.png", MimeType = "image/png",
            Buffer = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="),
        });
        var response = await Page.Context.APIRequest.PostAsync(
            $"/api/work-items/{feature.Id}/attachments?screenMockup=true", new() { Headers = ClientHeaders, Multipart = form });
        response.Ok.ShouldBeTrue(await response.TextAsync());
    }

    protected static string DemoPath(DemoWorld world) => $"/api/projects/{world.ProjectId}/work-items/by-key/{world.Top.Key}/demo";

    protected async Task<DemoItem> CreateAsync(Guid projectId, string type, string title, Guid? parentId = null)
    {
        var written = (await SendAsync(Page.Context, "POST", "/api/work-items", new { projectId, type, title, parentId }))!;
        return new DemoItem(written["id"]!.GetValue<Guid>(), written["key"]!.GetValue<string>(), title);
    }

    protected async Task ChangeAsync(DemoItem item, object changes)
    {
        var read = (await SendAsync(Page.Context, "GET", $"/api/work-items/{item.Id}"))!;
        await SendAsync(Page.Context, "PATCH", $"/api/work-items/{item.Id}", new { expectedRevision = read["revision"]!.GetValue<int>(), changes });
    }

    // Moves the item to its type's first state of the category.
    protected async Task MoveAsync(Guid projectId, DemoItem item, string category)
    {
        var state = await ScalarAsync<Guid>(
            $"""
            SELECT s.id FROM state s JOIN work_item w ON w.id = '{item.Id}' AND s.type = w.type
            WHERE s.project_id = '{projectId}' AND s.category = '{category}' ORDER BY s.sort_order LIMIT 1
            """);
        await ChangeAsync(item, new { state = new { value = state } });
    }

    protected async Task FinishAsync(Guid projectId, DemoItem feature)
    {
        await MoveAsync(projectId, feature, "completed");
        await AgeAsync(feature);
    }

    // People take minutes between finishing, analysing and reopening; a test takes milliseconds, and the demo compares those times.
    // So what has already happened is dated a little earlier, which also keeps a host clock that steps back from reordering it.
    protected async Task AgeAsync(DemoItem feature)
    {
        await ExecuteAsync($"UPDATE feature_demo SET requested_at = requested_at - interval '1 minute', delivered_at = delivered_at - interval '1 minute' WHERE feature_id = '{feature.Id}'");
        await ExecuteAsync($"UPDATE retro_analysis SET created_at = created_at - interval '1 minute' WHERE feature_id = '{feature.Id}'");
        await ExecuteAsync($"UPDATE work_item SET state_changed_at = state_changed_at - interval '5 seconds' WHERE id = '{feature.Id}'");
    }

    // The analysis of the top Feature, saved the way an agent saves it: record_retro_analysis, previewed and then applied.
    protected async Task AnalyseAsync(DemoWorld world)
    {
        await using var mcp = await ConnectAgentAsync();
        Dictionary<string, object?> arguments = new()
        {
            ["project"] = world.ProjectKey, ["feature"] = world.Top.Key, ["points"] = Array.Empty<object>(), ["embedding_model"] = "test-model", ["report_markdown"] = "Nothing held this up.",
        };
        var preview = await CallAsync(mcp, "record_retro_analysis", arguments);
        arguments["plan"] = preview.StructuredContent!.Value.GetProperty("plan").GetString();
        await CallAsync(mcp, "record_retro_analysis", arguments);
    }

    // An agent of Priya's on the app's MCP endpoint.
    protected async Task<McpClient> ConnectAgentAsync()
    {
        var token = await Host.IssueAgentToken(TestUser.Priya, new HashSet<string> { "shiplean:read", "shiplean:write", "shiplean:plan" });
        return await McpTestClient.ConnectAsync(Host, token);
    }

    protected static async Task<CallToolResult> CallAsync(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, arguments);
        result.IsError.ShouldNotBe(true, result.StructuredContent?.ToString());
        return result;
    }

    protected Task<Guid> DemoItemIdAsync(DemoWorld world) => ScalarAsync<Guid>($"SELECT work_item_id FROM feature_demo WHERE feature_id = '{world.Top.Id}'");

    protected Task<long> SessionsAsync(DemoWorld world) =>
        ScalarAsync<long>($"SELECT count(*) FROM agent_session s JOIN work_item w ON w.id = s.work_item_id WHERE w.project_id = '{world.ProjectId}'");

    // What the newest session on the demo's hidden item was first sent: the filming instructions, with the upload link.
    protected async Task<string> DeliveredAsync(DemoWorld world) =>
        await ScalarAsync<string>(
            $"""
            SELECT d.body::text FROM agent_delivery d WHERE d.session_id = (SELECT id FROM agent_session WHERE work_item_id = '{await DemoItemIdAsync(world)}'
                ORDER BY created_at DESC LIMIT 1)
            ORDER BY d.created_at, d.seq LIMIT 1
            """);

    // The agent of the newest session: uploads the video on the link it was sent, then says it is done.
    protected async Task DeliverAsync(DemoWorld world, string line)
    {
        var link = Regex.Match(await DeliveredAsync(world), @"https?://[^\s""'<>)\]\\]+/api/uploads/demo\?token=[A-Za-z0-9_%.~-]+");
        link.Success.ShouldBeTrue("the delivery carries an upload link");
        await UploadAsync(link.Value, world, line);
        await RespondAsync(world, await ScalarAsync<Guid>(
            $"SELECT id FROM agent_session WHERE work_item_id = '{await DemoItemIdAsync(world)}' ORDER BY created_at DESC LIMIT 1"));
    }

    // One chapter for each Feature, over the 8 second fixture.
    protected async Task UploadAsync(string uploadUrl, DemoWorld world, string line)
    {
        // Filming takes minutes. Dated as it would be, the request is still before the delivery on a host clock that steps back.
        await ExecuteAsync($"UPDATE feature_demo SET requested_at = requested_at - interval '1 minute' WHERE feature_id = '{world.Top.Id}'");

        var chapters = new JsonObject
        {
            ["durationSeconds"] = 8,
            ["chapters"] = new JsonArray(
                new JsonObject { ["title"] = TopTitle, ["startSeconds"] = 0, ["featureKey"] = world.Top.Key },
                new JsonObject { ["title"] = ChildTitle, ["startSeconds"] = 4, ["featureKey"] = world.Child.Key }),
            ["features"] = new JsonArray(
                new JsonObject { ["key"] = world.Top.Key, ["screensChanged"] = true, ["screens"] = 1, ["clips"] = 1, ["pictures"] = 0 },
                new JsonObject { ["key"] = world.Child.Key, ["screensChanged"] = true, ["screens"] = 1, ["clips"] = 1, ["pictures"] = 0 }),
        };
        using var form = new MultipartFormDataContent
        {
            { Part(Encoding.UTF8.GetBytes(chapters.ToJsonString()), "application/json"), "chapters", "chapters.json" },
            { Part(Encoding.UTF8.GetBytes($"## {TopTitle}\n\n**Ann:** {line}\n"), "text/markdown"), "script", "script.md" },
            { Part(await File.ReadAllBytesAsync(FixturePath), "video/mp4"), "video", "demo.mp4" },
        };
        using var http = new HttpClient();
        using var response = await http.PostAsync(uploadUrl, form);
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
    }

    protected async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException($"No row for: {sql}"));
    }

    protected async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static ByteArrayContent Part(byte[] bytes, string type) => new(bytes) { Headers = { ContentType = new MediaTypeHeaderValue(type) } };

    // The agent's final response, on the Linear-compatible endpoint: it ends the session.
    private async Task RespondAsync(DemoWorld world, Guid sessionId)
    {
        const string Mutation = "mutation createAgentActivity($input: AgentActivityCreateInput!) { agentActivityCreate(input: $input) { success } }";
        var body = new JsonObject
        {
            ["query"] = Mutation,
            ["variables"] = new JsonObject { ["input"] = new JsonObject { ["agentSessionId"] = sessionId, ["content"] = new JsonObject { ["type"] = "response", ["body"] = "The demo is uploaded." } } },
        };
        using var http = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + "/linear/graphql") { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {world.CallbackToken}");
        using var response = await http.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.ShouldBeTrue(text);
        JsonNode.Parse(text)!["data"]!["agentActivityCreate"]!["success"]!.GetValue<bool>().ShouldBeTrue(text);
    }

    private static async Task SaveAgentSettingsAsync(IBrowserContext admin, Guid projectId, Guid connectionId)
    {
        var project = (await SendAsync(admin, "GET", $"/api/projects/{projectId}/settings"))!;
        var general = project["general"]!;
        var put = new JsonObject
        {
            ["general"] = new JsonObject
            {
                ["key"] = general["key"]!.DeepClone(), ["name"] = general["name"]!.DeepClone(), ["description"] = general["description"]!.DeepClone(),
                ["workingDays"] = general["workingDays"]!.DeepClone(), ["holidayCountry"] = general["holidayCountry"]?.DeepClone(),
                ["designEnabled"] = true, ["agentConnectionId"] = connectionId, ["repoUrl"] = "https://github.com/ShipLean/ShipLean.git", ["repoBaseBranch"] = "main",
            },
            ["members"] = new JsonArray([.. project["members"]!.AsArray().Select(m => (JsonNode)new JsonObject { ["email"] = m!["email"]!.DeepClone(), ["role"] = m["role"]!.DeepClone() })]),
            ["sprints"] = project["sprints"]?.DeepClone(),
            ["states"] = new JsonObject { ["add"] = new JsonArray(), ["update"] = new JsonArray(), ["reorder"] = new JsonArray(), ["remove"] = new JsonArray() },
        };
        await SendAsync(admin, "PUT", $"/api/projects/{projectId}/settings", put);
    }

    protected static async Task<JsonNode?> SendAsync(IBrowserContext context, string method, string path, object? body = null)
    {
        var options = new APIRequestContextOptions { Method = method, Headers = ClientHeaders };
        if (body is not null)
        {
            options.DataObject = body;
        }

        var response = await context.APIRequest.FetchAsync(path, options);
        var text = await response.TextAsync();
        response.Ok.ShouldBeTrue($"{method} {path} answered {response.Status}: {text}");
        return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
    }

    protected sealed record DemoItem(Guid Id, string Key, string Title);

    protected sealed record DemoWorld(
        Guid ProjectId, string ProjectKey, DemoItem Top, DemoItem Child, DemoItem TopStory, DemoItem ChildStory, string CallbackToken);
}
