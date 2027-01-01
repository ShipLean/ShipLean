using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Findings.Names;

// Source is web or mcp.
public sealed record FindingsNameDto(
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("name")] string Name);
