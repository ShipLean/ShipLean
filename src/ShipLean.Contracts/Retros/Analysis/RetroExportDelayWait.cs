using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Retros.Analysis;

// Items are the keys of the items that waited.
public sealed record RetroExportDelayWait(
    [property: JsonPropertyName("from")] DateTimeOffset From,
    [property: JsonPropertyName("to")] DateTimeOffset To,
    [property: JsonPropertyName("hours")] double Hours,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("pull_request")] string? PullRequest,
    [property: JsonPropertyName("items")] IReadOnlyList<string> Items);
