using System.Diagnostics;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Cursor;
using ShipLean.TestSupport.TaskChanges;
using ShipLean.Contracts.Agents.Cursor;
using static ShipLean.TestSupport.TaskChanges.FakeCodeHost;

namespace ShipLean.WebApi.Tests.AgentDispatch.Cursor.Journeys;

// The agent's side of a run on a self-hosted pool: it takes the MCP server entry out of the create ShipLean sent Cursor, starts that very command (the
// Python relay, in the launcher's order of runtimes) with that environment, and calls /mcp through it with the session token. Nothing here knows the token:
// it comes out of what Cursor was sent. The host is only http, so a forwarder with a certificate of its own fronts it for the relay.
[TestFixture]
internal class AgentReportsBackJourney : CursorJourneyFixture
{
    private const string Repo = "github.com/acme/storefront";

    protected override void AddDoubles(IServiceCollection services) => services.AddFakeCodeHost(new FakeCodeHost());

    [Test]
    public async Task AgentReportsBack_WhenTheAgentCallsMcpThroughTheRelay_ShouldCommentAddCommitsAndMoveTheItem()
    {
        Assume.That(RelayRuntimeIsInstalled(), "python3 is not installed on this host, so the relay was not exercised.");
        await using var forwarder = new TlsForwarder();
        await forwarder.StartAsync(Host.BaseUrl);
        var (arranged, itemId) = await ArrangeAsync(new CursorConnectionSettings(Pool: "home-pool", AgentOrigin: forwarder.Url));
        string itemKey;
        string taskKey;
        Guid taskId;
        await using (var database = await OpenDatabaseAsync())
        {
            itemKey = await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @itemId", new { itemId });
            taskId = await new WorkItemBuilder(arranged.Project.Project.Id).WithType("task").WithTitle("The agent's task").InsertAsync(database);
            await database.ExecuteAsync("UPDATE work_item SET parent_id = @itemId, parent_type = 'story' WHERE id = @taskId", new { itemId, taskId });
            taskKey = await database.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @taskId", new { taskId });
        }

        Cursor.Answer(CursorWire.StreamRun, 200, StillRunning, CursorWire.SseType);
        var sessionId = await StartAgentAsync(itemId);
        await DeliverAsync(sessionId);
        var created = CreateOf(sessionId);
        var relay = JsonNode.Parse(created.Body)!["mcpServers"]!.AsArray().Single(s => s!["name"]!.GetValue<string>() == "shiplean")!;
        relay["type"]!.GetValue<string>().ShouldBe("stdio");

        var lines = await RunRelayAsync(relay, forwarder.CertFile,
        [
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26","capabilities":{},"clientInfo":{"name":"fake-agent","version":"1"}}}""",
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            Call(2, "comment", $$"""{"item":"{{itemKey}}","text":"Started on it."}"""),
            Call(3, "add_commits", $$"""{"item":"{{taskKey}}","commits":[{"repo":"{{Repo}}","sha":"{{Shas.First}}"}]}"""),
            Call(4, "update_progress", $$"""{"item":"{{itemKey}}","state":"Active"}"""),
        ]);

        lines.Count.ShouldBe(4, string.Join("\n", lines));
        lines.Select(line => JsonNode.Parse(line)!).ShouldAllBe(reply => reply["error"] == null && reply["result"]!["isError"] == null, string.Join("\n", lines));
        await using var check = await OpenDatabaseAsync();
        (await check.QuerySingleAsync<int>("SELECT count(*)::int FROM comment WHERE work_item_id = @itemId AND body LIKE '%Started on it.%'", new { itemId })).ShouldBe(1);
        (await check.QuerySingleAsync<int>("SELECT count(*)::int FROM work_item_commit WHERE work_item_id = @taskId AND sha = @sha", new { taskId, sha = Shas.First })).ShouldBe(1);
        (await check.QuerySingleAsync<string>("SELECT s.name FROM work_item w JOIN state s ON s.id = w.state_id WHERE w.id = @itemId", new { itemId })).ShouldBe("Active");
        (await check.QuerySingleAsync<DateTimeOffset?>("SELECT agent_contacted_at FROM agent_session WHERE id = @sessionId", new { sessionId })).ShouldNotBeNull();
    }

    private static string Call(int id, string tool, string arguments)
        => $$$"""{"jsonrpc":"2.0","id":{{{id}}},"method":"tools/call","params":{"name":"{{{tool}}}","arguments":{{{arguments}}}}}""";

    private static bool RelayRuntimeIsInstalled() => new[] { "/usr/local/bin", "/usr/bin", "/bin" }.Any(d => File.Exists(Path.Combine(d, "python3")));

    // Starts the entry's command with its args and env, trusting the forwarder's certificate and going direct (no proxy), and returns the lines it answers.
    private static async Task<IReadOnlyList<string>> RunRelayAsync(JsonNode server, string certFile, IReadOnlyList<string> requests)
    {
        var start = new ProcessStartInfo(server["command"]!.GetValue<string>()) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in server["args"]!.AsArray())
        {
            start.ArgumentList.Add(arg!.GetValue<string>());
        }

        foreach (var proxy in new[] { "HTTPS_PROXY", "https_proxy", "HTTP_PROXY", "http_proxy", "ALL_PROXY", "all_proxy" })
        {
            start.Environment.Remove(proxy);
        }

        foreach (var (key, value) in server["env"]!.AsObject())
        {
            start.Environment[key] = value!.GetValue<string>();
        }

        start.Environment["SSL_CERT_FILE"] = certFile;
        using var process = Process.Start(start)!;
        using var bound = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        foreach (var request in requests)
        {
            await process.StandardInput.WriteLineAsync(request);
        }

        process.StandardInput.Close();
        var lines = new List<string>();
        while (await process.StandardOutput.ReadLineAsync(bound.Token) is { } line)
        {
            lines.Add(line);
        }

        await process.WaitForExitAsync(bound.Token);
        return lines;
    }
}
