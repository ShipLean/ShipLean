namespace ShipLean.Contracts.Agents.Cursor;

// One MCP server a Cursor agent is started with. Transport is "stdio" (Command, Args, Env: the server runs on the worker) or "http"
// (Url, Headers: Cursor's cloud calls it). The fields of the other form are null.
public sealed record CursorMcpServer(
    string Name,
    string Transport,
    string? Command = null,
    IReadOnlyList<string>? Args = null,
    IReadOnlyDictionary<string, string>? Env = null,
    string? Url = null,
    IReadOnlyDictionary<string, string>? Headers = null);
