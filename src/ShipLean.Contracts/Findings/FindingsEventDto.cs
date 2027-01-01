using System.Text.Json;

namespace ShipLean.Contracts.Findings;

// One event of a batch (K1). Person is the mcp library's; the web library puts it on the batch. Installation, Outcome,
// DurationMs and Agent are mcp only. A tag's value is a string, a number or a boolean, so it stays a JsonElement.
public sealed record FindingsEventDto(
    string? Name,
    double? Number,
    IReadOnlyDictionary<string, JsonElement>? Tags,
    long? At,
    string? Installation,
    string? Person,
    string? Outcome,
    int? DurationMs,
    FindingsEventAgentDto? Agent);
