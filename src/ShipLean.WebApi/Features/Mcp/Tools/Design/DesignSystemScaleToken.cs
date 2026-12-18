using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

public sealed record DesignSystemScaleToken(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("value")] string? Value);
