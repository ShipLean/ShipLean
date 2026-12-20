namespace ShipLean.TestSupport.Cursor;

// The wire shapes of Cursor's Cloud Agents API, pinned as canned bodies. FakeCursorServer answers with them and CursorAgentsApiContractTests
// expect the real client to read them into the contract's records. A change here is a change to the wire contract.
public static class CursorWire
{
    public const string AgentId = "bc-6f1c2d5e-0b0a-4c55-9d2e-2a0c8f3f7a11";
    public const string RunId = "run-1";
    public const string AgentUrl = "https://cursor.com/agents/bc-6f1c2d5e-0b0a-4c55-9d2e-2a0c8f3f7a11";
    public const string SubToken = "cur_sub_abc123";
    public const string SubTokenExpiresAt = "2026-12-20T10:00:00+00:00";

    public const string JsonType = "application/json";
    public const string SseType = "text/event-stream";

    // Route keys: the method and the path with {id} and {runId} for the agent and run ids.
    public const string MintSubToken = "POST /v1/sub-tokens";
    public const string CreateAgent = "POST /v1/agents";
    public const string CreateRun = "POST /v1/agents/{id}/runs";
    public const string CancelRun = "POST /v1/agents/{id}/runs/{runId}/cancel";
    public const string Archive = "POST /v1/agents/{id}/archive";
    public const string Unarchive = "POST /v1/agents/{id}/unarchive";
    public const string StreamRun = "GET /v1/agents/{id}/runs/{runId}/stream";
    public const string GetRun = "GET /v1/agents/{id}/runs/{runId}";
    public const string GetUsage = "GET /v1/agents/{id}/usage";
    public const string ListModels = "GET /v1/models";

    public const string SubTokenBody = $$"""{"token":"{{SubToken}}","expiresAt":"{{SubTokenExpiresAt}}"}""";

    public const string AgentCreatedBody = $$"""{"agentId":"{{AgentId}}","runId":"{{RunId}}","url":"{{AgentUrl}}"}""";

    public const string RunCreatedBody = """{"runId":"run-2"}""";

    public const string EmptyBody = "{}";

    public const string RunBody = """{"status":"FINISHED","summary":"Opened a pull request."}""";

    public const string UsageBody = """{"inputTokens":1200,"outputTokens":340,"costUsd":0.42}""";

    public const string ModelsBody = """{"models":[{"id":"composer-2","name":"Composer 2"},{"id":"claude-sonnet","name":"Sonnet"}]}""";

    // One SSE event per block: `event:` is the kind, `data:` a JSON object with the text and, on a status event, the status.
    public const string StreamBody =
        "event: thought\ndata: {\"text\":\"Reading the item\"}\n\n"
        + "event: action\ndata: {\"text\":\"Edited Program.cs\"}\n\n"
        + "event: response\ndata: {\"text\":\"Done.\"}\n\n"
        + "event: status\ndata: {\"status\":\"FINISHED\"}\n\n";

    public const string ErrorBody = """{"error":{"message":"Nope"}}""";
}
