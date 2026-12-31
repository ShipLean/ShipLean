namespace ShipLean.Contracts.Demos;

// WaitsForAnalysis: a request waits for the retro analysis, so Status is Blocked, or Ready when an older link delivered a video since.
// FinishedAt is UTC. DurationLabel is null when there is no video. PageUrl is a path (/p/...), not an absolute URL.
public sealed record FeatureDemoListRowDto(string Key, string Title, DateTimeOffset FinishedAt, FeatureDemoStatus Status, bool WaitsForAnalysis, string? DurationLabel, string PageUrl);
