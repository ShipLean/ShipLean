namespace ShipLean.Contracts.Demos;

// DeletedLabel says when the video was deleted from YouTube and by whom; a deleted video has only its state and this label.
// Warning says what YouTube did not take for a video that is up, such as its thumbnail.
public sealed record SprintDemoYouTubeDto(
    YouTubeDemoState State, string? WatchUrl, string? EmbedUrl, YouTubeVisibility? Privacy, string? FailureMessage, string? DeletedLabel = null,
    string? Warning = null);
