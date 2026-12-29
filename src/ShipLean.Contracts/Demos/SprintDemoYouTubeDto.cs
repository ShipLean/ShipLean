namespace ShipLean.Contracts.Demos;

// DeletedLabel says when the video was deleted from YouTube and by whom; a deleted video has only its state and this label.
public sealed record SprintDemoYouTubeDto(
    YouTubeDemoState State, string? WatchUrl, string? EmbedUrl, YouTubeVisibility? Privacy, string? FailureMessage, string? DeletedLabel = null);
