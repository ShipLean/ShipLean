using System.Text.Json.Serialization;
using ShipLean.Contracts.Delays;

namespace ShipLean.Contracts.Retros.Analysis;

// A big delay of the export's scope. Feature is its key.
public sealed record RetroExportDelay(
    [property: JsonPropertyName("feature")] string Feature,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("kind")] FeatureDelayKind Kind,
    [property: JsonPropertyName("hours")] double Hours,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("share_of_build")] double ShareOfBuild,
    [property: JsonPropertyName("waits")] IReadOnlyList<RetroExportDelayWait> Waits);
