using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using ShipLean.TestSupport;

namespace ShipLean.AcceptanceTests.Journeys.Agents;

// What the automation journeys arrange and do behind the pages: an automation on SHIP's Stories board, bugs for it to act on,
// and a pretend agent that reports through the Linear-compatible endpoint with its connection's token, as a real one does.
public sealed class AutomationJourney(IPage page, string baseUrl, string connectionString) : IDisposable
{
    private const string CreateAgentActivity =
        "mutation createAgentActivity($input: AgentActivityCreateInput!) { agentActivityCreate(input: $input) { success } }";

    private static readonly Dictionary<string, string> Client = new() { ["X-ShipLean-Client"] = "automation-journey" };

    private readonly HttpClient agent = new() { BaseAddress = new Uri(baseUrl) };

    // A connection of its own for SHIP, and these transitions for bugs, replacing what the Stories board had. No From means any state.
    public async Task ArrangeAsync(string agentName, params (string[] Froms, string To)[] transitions)
    {
        await ConnectAsync(agentName);
        var rules = new JsonArray();
        foreach (var (froms, to) in transitions)
        {
            var refs = new JsonArray();
            foreach (var from in froms)
            {
                refs.Add(await StateRefAsync(from));
            }
            rules.Add(new JsonObject
            {
                ["id"] = Guid.NewGuid().ToString("N"),
                ["type"] = "bug",
                ["from"] = refs.Count == 0 ? null : refs[0]!.DeepClone(),
                ["froms"] = refs,
                ["to"] = await StateRefAsync(to),
                ["actions"] = new JsonArray(new JsonObject { ["id"] = "send", ["kind"] = "agent", ["prompt"] = "Look into it.", ["connectionId"] = null }),
            });
        }
        await ExecuteAsync(
            "UPDATE board SET settings = jsonb_set(settings, '{transitions}', @rules::jsonb) WHERE project_id = @project AND level = 'stories'",
            ("rules", rules.ToJsonString()), ("project", SeedIds.Projects.Ship));
    }

    // The connection alone: SHIP sends to it, and the pretend agent reports with its token.
    public async Task ConnectAsync(string agentName)
    {
        var connection = await ApiAsync("POST", "/api/instance/agent-connections", new { name = agentName, receiverUrl = "https://relay.example.com/hook" });
        agent.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", connection.GetProperty("callbackToken").GetString());
        await ExecuteAsync(
            """
            UPDATE project SET agent_connection_id = @connection, repo_url = 'https://github.com/ShipLean/ShipLean.git', repo_base_branch = 'develop'
            WHERE id = @project
            """,
            ("connection", connection.GetProperty("connection").GetProperty("id").GetGuid()), ("project", SeedIds.Projects.Ship));
        // LiveSessionAsync asks from inside the page, which needs a page of the app.
        await page.GotoAsync("/");
    }

    public async Task<(Guid Id, string Key)> CreateBugAsync(string title)
    {
        var bug = await ApiAsync("POST", "/api/work-items", new { projectId = SeedIds.Projects.Ship, type = "bug", title });
        return (bug.GetProperty("id").GetGuid(), bug.GetProperty("key").GetString()!);
    }

    // A person's move, as the signed-in user of the page.
    public async Task MoveAsync(Guid itemId, string stateName)
    {
        var item = await ApiAsync("GET", $"/api/work-items/{itemId}");
        await ApiAsync("PATCH", $"/api/work-items/{itemId}", new
        {
            expectedRevision = item.GetProperty("revision").GetInt32(),
            changes = new { state = new { value = await StateIdAsync(stateName) } },
        });
    }

    public Task<string> StateOfAsync(Guid itemId) => QueryAsync<string>(
        "SELECT s.name FROM work_item w JOIN state s ON s.id = w.state_id WHERE w.id = @id", ("id", itemId));

    public Task<long> SessionCountAsync(Guid itemId) => QueryAsync<long>("SELECT count(*) FROM agent_session WHERE work_item_id = @id", ("id", itemId));

    // The agent starts after the move commits: ask, in the page, until the item's agent panel lists a live session.
    public async Task<Guid> LiveSessionAsync(Guid itemId)
    {
        var id = await page.EvaluateAsync<string?>(
            """
            async id => {
              for (let tries = 0; tries < 100; tries++) {
                const { sessions } = await (await fetch(`/api/work-items/${id}/agent-sessions`)).json();
                const live = sessions.find(s => ['submitted', 'working', 'inputRequired'].includes(s.state));
                if (live) return live.id;
                await new Promise(next => setTimeout(next, 100));
              }
              return null;
            }
            """, itemId.ToString());
        id.ShouldNotBeNull("an agent session should be live on the item");
        return Guid.Parse(id);
    }

    // type: thought, response (ends the session) or error (fails it).
    public async Task ReportAsync(Guid sessionId, string type, string body)
    {
        using var response = await agent.PostAsJsonAsync(
            "/linear/graphql", new { query = CreateAgentActivity, variables = new { input = new { agentSessionId = sessionId, content = new { type, body } } } });
        var answer = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        response.IsSuccessStatusCode.ShouldBeTrue(answer.ToJsonString());
        answer["errors"].ShouldBeNull(answer.ToJsonString());
    }

    public static string Closing(string text, string stateName) => $"{text}\n\n```shiplean-state\n{stateName}\n```";

    public void Dispose() => agent.Dispose();

    private async Task<Guid> StateIdAsync(string name) => await QueryAsync<Guid>(
        "SELECT id FROM state WHERE project_id = @project AND type = 'bug' AND name = @name", ("project", SeedIds.Projects.Ship), ("name", name));

    private async Task<JsonObject> StateRefAsync(string name) => new() { ["stateId"] = await StateIdAsync(name), ["name"] = name };

    private async Task<JsonElement> ApiAsync(string method, string path, object? body = null)
    {
        var options = new APIRequestContextOptions { Method = method, Headers = Client, DataObject = body };
        var response = await page.Context.APIRequest.FetchAsync(path, options);
        var text = await response.TextAsync();
        response.Ok.ShouldBeTrue(text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<T> QueryAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = Command(connection, sql, parameters);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    private async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = Command(connection, sql, parameters);
        await command.ExecuteNonQueryAsync();
    }

    private static NpgsqlCommand Command(NpgsqlConnection connection, string sql, (string Name, object Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }
        return command;
    }
}
