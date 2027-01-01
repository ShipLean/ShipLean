namespace ShipLean.Contracts.Demos;

// Analytics is one of DemoAnalytics.Reported, or null when the agent did not say. Features has one entry for each Feature the video has a chapter about;
// an upload must send it, so it is null only in a file stored before uploads carried it.
public sealed record DemoChaptersJson(
    decimal DurationSeconds, IReadOnlyList<DemoChapterJson> Chapters, string? Analytics = null, IReadOnlyList<DemoFeatureScreensJson>? Features = null);
