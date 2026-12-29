namespace ShipLean.Contracts.Attachments;

// Where a video published with publish_video is on its way to YouTube. A video the project had no connected channel for has no state (null).
public enum AttachmentYouTubeState
{
    Pending,
    Published,
    Failed,
    Deleted,
}
