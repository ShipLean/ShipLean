using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Findings.Report;

// The listed names for one value of the tag. Value is null for the events without the tag.
public sealed record FindingsTagValueDto(
    [property: JsonPropertyName("value")] string? Value,
    [property: JsonPropertyName("people")] int? People,
    [property: JsonPropertyName("uses")] int Uses,
    [property: JsonPropertyName("uses_before")] int UsesBefore);
