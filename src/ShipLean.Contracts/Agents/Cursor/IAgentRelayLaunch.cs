namespace ShipLean.Contracts.Agents.Cursor;

// The MCP server an agent is launched with so it can reach ShipLean's /mcp with its session token. A self-hosted pool gets the stdio relay
// (its worker may sit where only stdio reaches ShipLean); Cursor's cloud gets the http form.
public interface IAgentRelayLaunch
{
    CursorMcpServer For(Uri mcpUrl, string token, bool selfHostedPool);
}
