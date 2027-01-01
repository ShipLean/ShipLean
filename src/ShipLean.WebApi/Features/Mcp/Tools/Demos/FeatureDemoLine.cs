using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Demos;

// One finished Feature of list_feature_demos. Length is null when there is no video.
public sealed record FeatureDemoLine(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("finished_at")] DateTimeOffset FinishedAt,
    [property: JsonPropertyName("demo_status")] string DemoStatus,
    [property: JsonPropertyName("waits_for_analysis")] bool WaitsForAnalysis,
    [property: JsonPropertyName("length")] string? Length,
    [property: JsonPropertyName("demo_url")] string DemoUrl);
