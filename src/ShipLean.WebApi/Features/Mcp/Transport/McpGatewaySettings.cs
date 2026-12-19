using System.Collections.Frozen;
using Microsoft.Extensions.Configuration;
using ShipLean.Application.Identity;

namespace ShipLean.WebApi.Features.Mcp.Transport;

// SHIPLEAN_MCP_GATEWAY_EMAIL_HEADER and SHIPLEAN_MCP_GATEWAY_AGENT_HEADER with SHIPLEAN_MCP_GATEWAY_AGENTS.
// Unset (or blank), /mcp ignores that gateway path and accepts only an agent bearer (email and agent headers ignored when off).
// Set, the named header is trusted only because a proxy in front writes it and strips any copy the client sent.
public sealed record McpGatewaySettings(string? EmailHeader, string? AgentHeader, FrozenDictionary<string, string> Agents)
{
    public const string EmailHeaderKey = "SHIPLEAN_MCP_GATEWAY_EMAIL_HEADER";
    public const string AgentHeaderKey = "SHIPLEAN_MCP_GATEWAY_AGENT_HEADER";
    public const string AgentsKey = "SHIPLEAN_MCP_GATEWAY_AGENTS";

    public static McpGatewaySettings Off { get; } = new((string?)null, null, FrozenDictionary<string, string>.Empty);

    public bool AgentMappingEnabled => AgentHeader is not null && Agents.Count > 0;

    public static McpGatewaySettings Parse(IConfiguration configuration)
    {
        var emailHeader = configuration[EmailHeaderKey]?.Trim();
        emailHeader = string.IsNullOrEmpty(emailHeader) ? null : emailHeader;

        var agentHeader = configuration[AgentHeaderKey]?.Trim();
        agentHeader = string.IsNullOrEmpty(agentHeader) ? null : agentHeader;

        var agents = agentHeader is null
            ? FrozenDictionary<string, string>.Empty
            : ParseAgents(configuration[AgentsKey]);

        return new McpGatewaySettings(emailHeader, agentHeader, agents);
    }

    private static FrozenDictionary<string, string> ParseAgents(string? raw)
    {
        raw = raw?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return FrozenDictionary<string, string>.Empty;
        }

        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var segment in raw.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = segment.IndexOf('=');
            if (equals <= 0 || equals == segment.Length - 1)
            {
                throw new InvalidOperationException($"{AgentsKey} must be comma-separated name=email pairs.");
            }

            var name = segment[..equals].Trim();
            if (name.Length == 0)
            {
                throw new InvalidOperationException($"{AgentsKey} must be comma-separated name=email pairs.");
            }

            var emailRaw = segment[(equals + 1)..].Trim();
            if (IdentityInput.Email(emailRaw) is not { } email)
            {
                throw new InvalidOperationException($"{AgentsKey} contains an unusable email.");
            }

            if (!map.TryAdd(name, email))
            {
                throw new InvalidOperationException($"{AgentsKey} contains a repeated agent name.");
            }
        }

        return map.ToFrozenDictionary(StringComparer.Ordinal);
    }
}