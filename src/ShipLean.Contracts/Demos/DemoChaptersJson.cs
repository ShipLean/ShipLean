namespace ShipLean.Contracts.Demos;

// Analytics is one of DemoAnalytics.Reported, or null when the agent did not say.
public sealed record DemoChaptersJson(decimal DurationSeconds, IReadOnlyList<DemoChapterJson> Chapters, string? Analytics = null);
