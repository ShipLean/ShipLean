using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Findings.Report;

// One name under one source. Source is null for a name that has never arrived.
public sealed record FindingsReportNameDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("source")] string? Source,
    [property: JsonPropertyName("people")] int? People,
    [property: JsonPropertyName("uses")] int Uses,
    [property: JsonPropertyName("uses_before")] int UsesBefore,
    [property: JsonPropertyName("number_total")] double? NumberTotal);
