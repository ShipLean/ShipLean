using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// label: tokens, rules, logo or screens. Path is in the repository.
public sealed record DesignSystemFile(
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("path")] string Path);
