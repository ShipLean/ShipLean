using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Cursor;

namespace ShipLean.AcceptanceTests.Journeys.Agents;

// What the Cursor journeys share: a Cursor connection at a FakeCursorServer, made the project's connection, and the deliverer run by hand
// because the acceptance host (HostProfile.Test) has no delivery loop. Everything after the pass is the real deliverer, transport and HTTP client.
public abstract class CursorJourneyTest : SeededAcceptanceTest
{
    protected const string ApiKey = "crsr_test_key_0001";

    private static readonly Dictionary<string, string> Client = new() { ["X-ShipLean-Client"] = "cursor-journey" };

    protected async Task<JsonElement> ApiAsync(string method, string path, object? body = null)
    {
        var options = new APIRequestContextOptions { Method = method, Headers = Client, DataObject = body };
        var response = await Page.Context.APIRequest.FetchAsync(path, options);
        var text = await response.TextAsync();
        response.Ok.ShouldBeTrue(text);
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    protected async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }
        await command.ExecuteNonQueryAsync();
    }

    // A Cursor connection at the fake with the given live-session limit, made the project's connection with a repository.
    protected async Task<Guid> ConnectProjectAsync(FakeCursorServer cursor, int maxLive)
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
            "UPDATE project SET agent_connection_id = @connection, repo_url = 'https://github.com/ShipLean/ShipLean.git', repo_base_branch = 'develop' WHERE id = @project",
            ("connection", connectionId), ("project", SeedIds.Projects.Ship));
        return connectionId;
    }

    protected async Task DeliverDueAsync()
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var delivered = await scope.ServiceProvider.GetRequiredService<AgentDeliverer>().RunDueAsync(CancellationToken.None);
        delivered.ShouldBe(1);
    }

    protected async Task<(Guid Id, string Key)> CreateStoryAsync(string title)
    {
        var item = await ApiAsync("POST", "/api/work-items", new { projectId = SeedIds.Projects.Ship, type = "story", title });
        return (item.GetProperty("id").GetGuid(), item.GetProperty("key").GetString()!);
    }
}
