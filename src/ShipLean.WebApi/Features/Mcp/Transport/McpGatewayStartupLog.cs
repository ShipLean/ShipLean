namespace ShipLean.WebApi.Features.Mcp.Transport;

// Resolves McpGatewaySettings at startup, and when a gateway header is on says so. Header names and mapped agent names are not secrets; emails never are.
public sealed class McpGatewayStartupLog(McpGatewaySettings settings, ILogger<McpGatewayStartupLog> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (settings.EmailHeader is { } emailHeader)
        {
            logger.LogInformation(
                "MCP gateway: /mcp trusts the {Header} header as the caller. A proxy in front must set it and strip any copy the client sent.",
                emailHeader);
        }

        if (settings.AgentMappingEnabled)
        {
            logger.LogInformation(
                "MCP gateway: /mcp maps agents named in the {Header} header ({Agents}). A proxy in front must set it and strip any copy the client sent.",
                settings.AgentHeader,
                string.Join(", ", settings.Agents.Keys.Order(StringComparer.Ordinal)));
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}