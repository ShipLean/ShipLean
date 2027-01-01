namespace ShipLean.Contracts.Demos;

// What the video shows of one Feature: whether the Feature changed a screen, and how many recordings of its screens running the video has. Both are
// nullable so that a file that leaves one out is seen and refused. NoClipsReason is for a person, and is required when screens changed and Clips is 0.
public sealed record DemoFeatureScreensJson(string Key, bool? ScreensChanged, int? Clips, string? NoClipsReason = null);
