using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Retros.Analysis;

// A cause an earlier analysis of the project gave. Feature and Action are item keys.
public sealed record RetroExportCause(
    [property: JsonPropertyName("cause_ref")] string CauseRef,
    [property: JsonPropertyName("cause")] string Cause,
    [property: JsonPropertyName("feature")] string Feature,
    [property: JsonPropertyName("action")] string? Action);
