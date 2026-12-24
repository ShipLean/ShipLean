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

    public const string SubTokenBody = $$"""{"accessToken":"{{SubToken}}","expiresAt":"{{SubTokenExpiresAt}}"}""";

    public const string AgentCreatedBody = $$$"""{"agent":{"id":"{{{AgentId}}}","url":"{{{AgentUrl}}}","latestRunId":"{{{RunId}}}"},"run":{"id":"{{{RunId}}}","agentId":"{{{AgentId}}}","status":"CREATING"}}""";

    public const string RunCreatedBody = """{"run":{"id":"run-2","status":"CREATING"}}""";

    public const string SteeredRunBody = """{"delivery":"steered","runId":"run-2"}""";

    public const string EmptyBody = "{}";

    public const string RunBody = """{"id":"run-1","status":"FINISHED","result":"Opened a pull request."}""";

    public const string UsageBody = """{"totalUsage":{"inputTokens":1200,"outputTokens":340,"cacheWriteTokens":0,"cacheReadTokens":0,"totalTokens":1540},"runs":[{"id":"run-1","usage":{"inputTokens":1200,"outputTokens":340,"cacheWriteTokens":0,"cacheReadTokens":0,"totalTokens":1540}}]}""";

    public const string ModelsBody = """{"items":[{"id":"composer-2","displayName":"Composer 2"},{"id":"claude-sonnet","displayName":"Sonnet"}]}""";

    // One SSE event per block: `event:` is the kind, `data:` a JSON object with the text and, on a status event, the status. A line that
    // starts with a colon is a keep-alive comment and no event.
    public const string StreamBody =
        ": ping\n\n"
        + "event: thought\ndata: {\"text\":\"Reading the item\"}\n\n"
        + "event: action\ndata: {\"text\":\"Edited Program.cs\"}\n\n"
        + "event: response\ndata: {\"text\":\"Done.\"}\n\n"
        + "event: status\ndata: {\"status\":\"FINISHED\"}\n\n";

    // The mcpServers entries of a create, pinned in both forms. "type" is the transport discriminator (CursorMcpServer.Transport). The http
    // form carries url and headers; the stdio form carries command, args and env. The keys of the other form are left out.
    public const string McpUrl = "https://ship.example/mcp";
    public const string McpToken = "shl_as_abc123";
    public const string McpHttpServerJson = $$$"""{"name":"shiplean","type":"http","url":"{{{McpUrl}}}","headers":{"Authorization":"Bearer {{{McpToken}}}"}}""";
    public const string McpStdioServerJson = $$$"""{"name":"shiplean-relay","type":"stdio","command":"python3","args":["relay.py","--agent"],"env":{"SHIPLEAN_TOKEN":"{{{McpToken}}}"}}""";

    // A run that fails: a keep-alive comment first, then an error event and an ERROR status.
    public const string StreamFailedBody =
        ": ping\n\n"
        + "event: thought\ndata: {\"text\":\"Trying\"}\n\n"
        + "event: error\ndata: {\"text\":\"Boom\"}\n\n"
        + "event: status\ndata: {\"status\":\"ERROR\"}\n\n";

    public const string ErrorBody = """{"error":{"message":"Nope"}}""";
}
