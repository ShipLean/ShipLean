using System.Text.Json.Serialization;

namespace ShipLean.Contracts.Retros.Analysis;

// The big delays of an analysis: each has a cause (explained) or has none.
public sealed record RetroDelayCounts(
    [property: JsonPropertyName("total")] int Total,
    [property: JsonPropertyName("explained")] int Explained,
    [property: JsonPropertyName("unexplained")] int Unexplained);
