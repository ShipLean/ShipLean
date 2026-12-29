using ShipLean.Contracts.Demos;

namespace ShipLean.Contracts.Attachments;

// A video attachment's trip to YouTube (publish_video). Url and Privacy are set once it is published (Privacy is what YouTube reported back, which can
// differ from what was asked); Failure says why a send failed, and a failed send can be retried without uploading again. Warning, on a published video, says
// what YouTube didn't take (the thumbnail or the playlist); the video itself is up.
// DeletedLabel says when the video was deleted from YouTube and by whom; a deleted video has only its state and this label.
public sealed record AttachmentYouTubeDto(AttachmentYouTubeState State, string? Url, YouTubeVisibility? Privacy, string? Failure, string? Warning = null,
    string? DeletedLabel = null);
