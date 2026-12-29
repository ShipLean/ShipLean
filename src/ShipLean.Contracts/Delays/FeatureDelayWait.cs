namespace ShipLean.Contracts.Delays;

public sealed record FeatureDelayWait(DateTimeOffset From, DateTimeOffset To, double Hours, string Label, string? PullRequestUrl, IReadOnlyList<string> ItemKeys);
