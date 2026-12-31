namespace ShipLean.Contracts.Demos;

// Measure is null when the Feature records none. FinishedOn is the UTC date it moved to its completed state.
public sealed record SprintDemoResultsFeature(string Key, string Title, string Url, string Goal, string? Measure, DateOnly FinishedOn);
