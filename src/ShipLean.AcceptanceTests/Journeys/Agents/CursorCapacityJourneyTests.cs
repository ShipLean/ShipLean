using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.AgentPanel;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Cursor;

namespace ShipLean.AcceptanceTests.Journeys.Agents;

// A project whose agent connection is a Cursor connection pointing at a FakeCursorServer. Cursor answers the create of the agent with 429: the
// session ends failed with the reason and the panel offers Retry (B1). Retry while the pool is still full ends the new session the same way (B2).
// A project at the connection's live-session limit gets no Start, and the panel says why (B3).
[TestFixture]
public class CursorCapacityJourneyTests : SeededAcceptanceTest
{
    private const string ApiKey = "crsr_test_key_0001";
    private const string FullPool = """{"error":{"message":"All workers are busy"}}""";

    private static readonly Dictionary<string, string> Client = new() { ["X-ShipLean-Client"] = "cursor-capacity-journey" };

    private async Task<JsonElement> ApiAsync(string method, string path, object? body = null)
    {
        var options = new APIRequestContextOptions { Method = method, Headers = Client, DataObject = body };
        var response = await Page.Context.APIRequest.FetchAsync(path, options);
        var text = await response.TextAsync();
        response.Ok.ShouldBeTrue(text);
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    // A Cursor connection at the fake with the given live-session limit, made the project's connection with a repository.
    private async Task<Guid> ConnectProjectAsync(FakeCursorServer cursor, int maxLive)
    {
        var issued = await ApiAsync("POST", "/api/instance/agent-connections", new
        {
            name = $"Cursor {maxLive}",
            receiverUrl = "ignored",
            type = "cursor-cloud",
            apiKey = ApiKey,
            cursor = new { apiOrigin = cursor.Url, auth = "serviceAccount", autoCreatePr = true, demoCapable = false, maxLiveSessionsPerProject = maxLive },
        });
        var connectionId = issued.GetProperty("connection").GetProperty("id").GetGuid();
        await ExecuteAsync(
            $"UPDATE project SET agent_connection_id = '{connectionId}', repo_url = 'https://github.com/ShipLean/ShipLean.git', repo_base_branch = 'develop' WHERE id = '{SeedIds.Projects.Ship}'");
        return connectionId;
    }

    // The acceptance host has no delivery loop (nothing leaves the machine on a timer), so the test runs the due deliveries itself, as the
    // loop's pass does. Everything after that is the real deliverer, transport and HTTP client talking to the fake.
    private async Task DeliverDueAsync()
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var delivered = await scope.ServiceProvider.GetRequiredService<AgentDeliverer>().RunDueAsync(CancellationToken.None);
        delivered.ShouldBe(1);
    }

    private async Task<(Guid Id, string Key)> CreateStoryAsync(string title)
    {
        var item = await ApiAsync("POST", "/api/work-items", new { projectId = SeedIds.Projects.Ship, type = "story", title });
        return (item.GetProperty("id").GetGuid(), item.GetProperty("key").GetString()!);
    }

    [Test]
    public async Task Start_WhenCursorHasNoRoom_ShouldEndWithTheReasonAndRetryEndsTheSameWhileFull()
    {
        // Arrange: Cursor answers every create with 429, and a story on a project that uses the connection.
        await using var cursor = await FakeCursorServer.StartAsync();
        cursor.Answer(CursorWire.CreateAgent, 429, FullPool);
        await ConnectProjectAsync(cursor, 5);
        var (itemId, key) = await CreateStoryAsync("Capacity end");
        var screen = new WorkItemScreen(Page);
        await screen.OpenAsync("SHIP", key);
        var panel = new AgentPanelScreen(Page);

        // B1: Start agent; the session ends failed with the capacity reason, and Retry says what it will do.
        await Page.RunAndWaitForApiAsync($"/api/work-items/{itemId}/agent-session", "POST", () => panel.Start.ClickAsync());
        await DeliverDueAsync();
        await Expect(panel.State).ToHaveAttributeAsync("data-state", "failed");
        await Expect(panel.SessionEnd).ToContainTextAsync("The agent platform had no room");
        await Expect(panel.Retry).ToBeVisibleAsync();
        await Expect(panel.RetryNote).ToContainTextAsync("Starts a new session on Cursor 5");
        cursor.Received.Count(r => r.Route == CursorWire.CreateAgent).ShouldBe(1);

        // B2: Retry while the pool is still full starts a new session that ends the same way; the first one moves under Earlier sessions.
        await Page.RunAndWaitForApiAsync($"/api/work-items/{itemId}/agent-session", "POST", () => panel.Retry.ClickAsync());
        await DeliverDueAsync();
        await Expect(panel.Earlier).ToBeVisibleAsync();
        await Expect(panel.State).ToHaveAttributeAsync("data-state", "failed");
        await Expect(panel.SessionEnd).ToContainTextAsync("The agent platform had no room");
        await Expect(panel.Retry).ToBeVisibleAsync();
        cursor.Received.Count(r => r.Route == CursorWire.CreateAgent).ShouldBe(2);
    }

    [Test]
    public async Task Start_WhenTheProjectIsAtTheConnectionsLimit_ShouldHideStartAndSayWhy()
    {
        // Arrange: a limit of one live session, and one live session already on another story of the project.
        await using var cursor = await FakeCursorServer.StartAsync();
        var connectionId = await ConnectProjectAsync(cursor, 1);
        var (liveId, _) = await CreateStoryAsync("Already running");
        await using (var database = new NpgsqlConnection(ConnectionString))
        {
            await database.OpenAsync();
            await new AgentSessionSeeds(liveId, connectionId).WithState("working").InsertAsync(database);
        }
        var (_, key) = await CreateStoryAsync("Blocked by the limit");

        // Act and assert: the second story offers no Start and the panel says the connection is at its limit.
        await new WorkItemScreen(Page).OpenAsync("SHIP", key);
        var panel = new AgentPanelScreen(Page);
        await Expect(panel.StartBlocked).ToContainTextAsync("at its limit of running sessions");
        await Expect(panel.Start).ToHaveCountAsync(0);
        cursor.Received.Count(r => r.Route == CursorWire.CreateAgent).ShouldBe(0);
    }
}
