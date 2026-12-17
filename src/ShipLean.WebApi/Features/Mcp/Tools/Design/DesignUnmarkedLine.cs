using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

public sealed record DesignUnmarkedLine(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("names")] IReadOnlyList<string> Names);
