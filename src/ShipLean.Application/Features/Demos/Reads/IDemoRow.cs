namespace ShipLean.Application.Features.Demos.Reads;

// The demo facts a sprint and a Feature both hold, which DemoReplyParts turns into the reply's parts.
internal interface IDemoRow
{
    Guid ProjectId { get; }

    string ProjectKey { get; }

    Guid? DemoWorkItemId { get; }

    string? ItemKey { get; }

    string? ItemTitle { get; }

    string? ItemType { get; }

    string? RequestedByName { get; }

    Guid? VideoAttachmentId { get; }

    Guid? ScriptAttachmentId { get; }

    Guid? ChaptersAttachmentId { get; }

    Guid? ThumbnailAttachmentId { get; }

    decimal? DurationSeconds { get; }

    DateTimeOffset? RequestedAt { get; }

    DateTimeOffset? UploadExpiresAt { get; }

    DateTimeOffset? DeliveredAt { get; }

    string YouTubeState { get; }

    string? YouTubeVideoId { get; }

    string? YouTubePrivacy { get; }

    string? YouTubeFailure { get; }

    string? YouTubeWarning { get; }

    DateTimeOffset? YouTubeDeletedAt { get; }

    string? YouTubeDeletedByName { get; }
}
