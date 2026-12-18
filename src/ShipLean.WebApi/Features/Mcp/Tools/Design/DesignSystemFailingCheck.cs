using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

public sealed record DesignSystemFailingCheck(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("found")] string Found,
    [property: JsonPropertyName("story")] string? Story);
