namespace ShipLean.Contracts.Demos;

// FinishedAt is UTC. DurationLabel is null when there is no video. PageUrl is a path (/p/...), not an absolute URL.
public sealed record FeatureDemoListRowDto(string Key, string Title, DateTimeOffset FinishedAt, FeatureDemoStatus Status, string? DurationLabel, string PageUrl);
