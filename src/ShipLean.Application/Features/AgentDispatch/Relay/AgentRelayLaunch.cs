using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Relay;

public sealed class AgentRelayLaunch : IAgentRelayLaunch
{
    public const string ServerName = "shiplean";

    // TODO: a self-hosted pool gets the stdio relay script once the relay script task ships it; until then every launch is the http form.
    public CursorMcpServer For(Uri mcpUrl, string token, bool selfHostedPool)
        => new(ServerName, "http", Url: mcpUrl.AbsoluteUri, Headers: new Dictionary<string, string> { ["Authorization"] = $"Bearer {token}" });
}
