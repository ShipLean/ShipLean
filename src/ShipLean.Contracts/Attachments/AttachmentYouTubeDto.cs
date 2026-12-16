using ShipLean.Contracts.Demos;

namespace ShipLean.Contracts.Attachments;

// A video attachment's trip to YouTube (publish_video). Url and Privacy are set once it is published (Privacy is what YouTube reported back, which can
// differ from what was asked); Failure says why a send failed, and a failed send can be retried without uploading again.
public sealed record AttachmentYouTubeDto(AttachmentYouTubeState State, string? Url, YouTubeVisibility? Privacy, string? Failure);
