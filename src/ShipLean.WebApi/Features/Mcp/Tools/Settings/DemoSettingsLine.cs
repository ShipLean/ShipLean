using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The Demos tab without YouTube. AgentMessage says why a demo can or cannot be made now.
internal sealed record DemoSettingsLine(
    [property: JsonPropertyName("automatic")] bool Automatic,
    [property: JsonPropertyName("environment")] string Environment,
    [property: JsonPropertyName("agent_ready")] bool AgentReady,
    [property: JsonPropertyName("agent_message")] string AgentMessage,
    [property: JsonPropertyName("logo_set")] bool LogoSet,
    [property: JsonPropertyName("brand_tokens")] string BrandTokens);
