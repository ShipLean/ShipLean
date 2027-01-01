using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using ShipLean.TestSupport;

namespace ShipLean.AcceptanceTests.Journeys.Findings;

// Sends the two sample batches of K1 to a running host, as an app would: signed out, with the app's name, the current time,
// and one person on one installation for both.
public static class FindingsSamples
{
    public const string Installation = "notes.example.com";

    private const string Person = "7b1e0f52-0c7e-4a0e-9d5f-3f1c2a6b8d10";

    private static readonly HttpClient Http = new();

    // The browser library's batch: its installation is the host of the Origin header.
    public static async Task<HttpStatusCode> SendWebAsync(
        string baseUrl, string app, string name = "note.exported", string installation = Installation)
    {
        var batch = await ReadAsync("batch-js.json", app);
        batch["person"] = Person;
        batch["events"]![0]!["name"] = name;
        return await PostAsync(baseUrl, batch, $"https://{installation}");
    }

    // The .NET package's batch: one tool call by an agent, with no Origin.
    public static async Task<HttpStatusCode> SendToolCallAsync(
        string baseUrl, string app, string name = "create_note", string installation = Installation)
    {
        var batch = await ReadAsync("batch-mcp.json", app);
        var call = batch["events"]![0]!;
        call["name"] = name;
        call["installation"] = installation;
        call["person"] = Person;
        return await PostAsync(baseUrl, batch, origin: null);
    }

    // The sample, moved to now: each event stays as long before the batch was sent as the sample has it.
    private static async Task<JsonNode> ReadAsync(string file, string app)
    {
        var path = Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "findings", file);
        var batch = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        var now = TimeProvider.System.GetUtcNow().ToUnixTimeMilliseconds();
        var moved = now - (long)batch["sent"]!;
        batch["app"] = app;
        batch["sent"] = now;
        foreach (var sent in batch["events"]!.AsArray())
        {
            sent!["at"] = (long)sent["at"]! + moved;
        }

        return batch;
    }

    private static async Task<HttpStatusCode> PostAsync(string baseUrl, JsonNode batch, string? origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/v1/findings")
        {
            Content = new StringContent(batch.ToJsonString(), Encoding.UTF8, "text/plain"),
        };
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        using var response = await Http.SendAsync(request);
        return response.StatusCode;
    }
}
