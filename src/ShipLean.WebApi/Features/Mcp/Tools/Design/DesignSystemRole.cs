using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

public sealed record DesignSystemRole(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("light")] string? Light,
    [property: JsonPropertyName("dark")] string? Dark,
    [property: JsonPropertyName("description")] string Description);
