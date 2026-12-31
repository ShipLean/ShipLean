namespace ShipLean.Contracts.Demos;

// FinishedAt is UTC. DurationLabel is null when there is no video.
public sealed record FeatureDemoListRowDto(string Key, string Title, DateTimeOffset FinishedAt, FeatureDemoStatus Status, string? DurationLabel, string PageUrl);
