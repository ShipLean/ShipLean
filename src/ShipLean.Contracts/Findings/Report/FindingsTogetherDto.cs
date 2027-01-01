using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Findings.Report;

// All the listed names added up, each person counted once. ChangePercent is null when UsesBefore is 0.
public sealed record FindingsTogetherDto(
    [property: JsonPropertyName("people")] int? People,
    [property: JsonPropertyName("people_share_percent")] int? PeopleSharePercent,
    [property: JsonPropertyName("uses")] int Uses,
    [property: JsonPropertyName("uses_before")] int UsesBefore,
    [property: JsonPropertyName("change_percent")] int? ChangePercent);
