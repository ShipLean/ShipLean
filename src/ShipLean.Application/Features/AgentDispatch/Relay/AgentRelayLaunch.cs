using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Relay;

public sealed class AgentRelayLaunch : IAgentRelayLaunch
{
    public const string ServerName = "shiplean";
    public const string UrlVariable = "SHIPLEAN_MCP_URL";
    public const string TokenVariable = "SHIPLEAN_TOKEN";
    public const string ConnectTimeoutVariable = "SHIPLEAN_RELAY_CONNECT_TIMEOUT_MS";
    public const string ConnectTimeoutMilliseconds = "30000";

    // A self-hosted pool gets the stdio relay, with the URL and the token in the environment so neither shows in a process list.
    // Cursor's cloud calls ShipLean directly over http.
    public CursorMcpServer For(Uri mcpUrl, string token, bool selfHostedPool)
        => selfHostedPool
            ? new CursorMcpServer(
                ServerName, "stdio", Command: "sh", Args: ["-c", AgentRelayScripts.Launcher],
                Env: new Dictionary<string, string> { [UrlVariable] = mcpUrl.AbsoluteUri, [TokenVariable] = token, [ConnectTimeoutVariable] = ConnectTimeoutMilliseconds })
            : new CursorMcpServer(
                ServerName, "http", Url: mcpUrl.AbsoluteUri,
                Headers: new Dictionary<string, string> { ["Authorization"] = $"Bearer {token}" });
}
