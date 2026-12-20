using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.TestSupport.AgentReceiver;

namespace ShipLean.AcceptanceTests.Lanes.Rituals;

// An agent relay as a test plays it, the way agent-relay goes: ShipLean delivers the run to the connection's receiver, the agent reads that
// delivery for the session id, and posts activities with the connection's callback token to the Linear-shaped GraphQL endpoint. DeliverAsync
// sends what ShipLean has queued (the hosted delivery loop is off in the test host) and waits for nothing: the receiver has the delivery when
// it returns. The agent's other half, a question or an end, is one call each (AskAsync, FinishAsync, FailAsync).
public sealed class RitualStandInAgent : IAsyncDisposable
{
    private const string CreateAgentActivity =
        "mutation createAgentActivity($input: AgentActivityCreateInput!) { agentActivityCreate(input: $input) { success } }";

    private readonly TestAgentReceiver _receiver;
    private readonly HttpClient _graphql;
    private readonly IServiceProvider _services;
    private readonly string _connectionString;

    private RitualStandInAgent(TestAgentReceiver receiver, HttpClient graphql, IServiceProvider services, string connectionString, Guid connectionId)
    {
        _receiver = receiver;
        _graphql = graphql;
        _services = services;
        _connectionString = connectionString;
        ConnectionId = connectionId;
    }

    public Guid ConnectionId { get; }

    // Adds the connection through the admin API (the page's context is signed in as an instance admin), pointing at a real loopback receiver.
    public static async Task<RitualStandInAgent> ConnectAsync(IAPIRequestContext api, string baseUrl, IServiceProvider services, string connectionString)
    {
        var receiver = new TestAgentReceiver();
        var response = await api.PostAsync("/api/instance/agent-connections", new APIRequestContextOptions
        {
            DataObject = new { name = $"Stand-in {Guid.NewGuid():N}", receiverUrl = receiver.Url },
            Headers = new Dictionary<string, string> { ["X-ShipLean-Client"] = "ritual-run-journey" },
        });
        var text = await response.TextAsync();
        response.Ok.ShouldBeTrue(text);
        var issued = JsonDocument.Parse(text).RootElement;
        var graphql = new HttpClient { BaseAddress = new Uri(baseUrl) };
        graphql.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issued.GetProperty("callbackToken").GetString());
        return new RitualStandInAgent(receiver, graphql, services, connectionString, issued.GetProperty("connection").GetProperty("id").GetGuid());
    }

    // Makes the connection and a repository the project's, so a ritual in it can start.
    public async Task ConnectProjectAsync(Guid projectId)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "UPDATE project SET agent_connection_id = @connection, repo_url = 'https://github.com/ShipLean/ShipLean.git', repo_base_branch = 'main' WHERE id = @project",
            connection);
        command.Parameters.AddWithValue("connection", ConnectionId);
        command.Parameters.AddWithValue("project", projectId);
        (await command.ExecuteNonQueryAsync()).ShouldBe(1);
    }

    // Takes the project's connection away, as when an admin removed it.
    public static async Task DisconnectProjectAsync(string connectionString, Guid projectId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE project SET agent_connection_id = NULL WHERE id = @project", connection);
        command.Parameters.AddWithValue("project", projectId);
        (await command.ExecuteNonQueryAsync()).ShouldBe(1);
    }

    // Sends the queued deliveries to the receiver, as the hosted loop does.
    public async Task DeliverAsync()
    {
        await _services.GetRequiredService<AgentDeliverer>().RunDueAsync(CancellationToken.None);
    }

    // The deliveries the receiver got for one run, in order: the `created` first, then each `prompted` (an answer, or the stop signal).
    public IReadOnlyList<JsonNode> DeliveriesFor(Guid runId) =>
        [.. _receiver.Received
            .Select(received => JsonNode.Parse(received.Text)!)
            .Where(body => body["shipleanRitual"]?["runId"]?.GetValue<Guid>() == runId)];

    public JsonNode CreatedFor(Guid runId) => DeliveriesFor(runId).Single(body => body["action"]!.GetValue<string>() == "created");

    public IReadOnlyList<JsonNode> PromptsFor(Guid runId) => [.. DeliveriesFor(runId).Where(body => body["action"]!.GetValue<string>() == "prompted")];

    // The session id the agent reads from the delivery of a run.
    public Guid SessionOf(Guid runId) => CreatedFor(runId)["agentSession"]!["id"]!.GetValue<Guid>();

    public Task ThinkAsync(Guid runId, string text) => PostAsync(runId, new { type = "thought", body = text });

    // The question, as agent-relay posts a ```shiplean-question block.
    public Task AskAsync(Guid runId, string question) => PostAsync(runId, new { type = "elicitation", body = question });

    // The closing message. After Stop it ends the run as canceled.
    public Task FinishAsync(Guid runId, string closing) => PostAsync(runId, new { type = "response", body = closing });

    public Task FailAsync(Guid runId, string reason) => PostAsync(runId, new { type = "error", body = reason });

    private async Task PostAsync(Guid runId, object content)
    {
        var input = new { agentSessionId = SessionOf(runId), content };
        using var response = await _graphql.PostAsJsonAsync("/linear/graphql", new { query = CreateAgentActivity, variables = new { input } });
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        response.IsSuccessStatusCode.ShouldBeTrue(body.ToJsonString());
        body["errors"].ShouldBeNull(body.ToJsonString());
    }

    public async ValueTask DisposeAsync()
    {
        _graphql.Dispose();
        await _receiver.DisposeAsync();
    }
}
