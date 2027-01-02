namespace ShipLean.Contracts.Demos;

// What the video shows of one Feature: whether the Feature changed a screen, how many new or changed screens it has, how many of them a recording
// shows working (one recording can show several), and how many the video shows in a still picture instead. All are nullable so that a file that leaves one out is seen and refused, and so
// that a file stored before Screens and Pictures existed still reads. NoClipsReason is for a person, and is required when screens changed and Clips is 0.
public sealed record DemoFeatureScreensJson(string Key, bool? ScreensChanged, int? Screens, int? Clips, int? Pictures, string? NoClipsReason = null);
