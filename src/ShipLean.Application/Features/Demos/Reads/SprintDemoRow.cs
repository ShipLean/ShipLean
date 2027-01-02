namespace ShipLean.Application.Features.Demos.Reads;

// The sprint with its demo_ columns, its project's key, its demo item's key, title and type, who asked for the demo and who deleted its YouTube video. This is the one place the demo_ columns are named for reading (K3).
internal sealed record SprintDemoRow(
    Guid Id,
    Guid ProjectId,
    string ProjectKey,
    string Name,
    string? RolloverStatus,
    Guid? DemoWorkItemId,
    string? ItemKey,
    string? ItemTitle,
    string? ItemType,
    string? RequestedByName,
    Guid? VideoAttachmentId,
    Guid? ScriptAttachmentId,
    Guid? ChaptersAttachmentId,
    Guid? ThumbnailAttachmentId,
    decimal? DurationSeconds,
    DateTimeOffset? RequestedAt,
    DateTimeOffset? UploadExpiresAt,
    DateTimeOffset? DeliveredAt,
    string? BlockedMessage,
    string YouTubeState,
    string? YouTubeVideoId,
    string? YouTubePrivacy,
    string? YouTubeFailure,
    string? YouTubeWarning,
    DateTimeOffset? YouTubeDeletedAt,
    string? YouTubeDeletedByName) : IDemoRow
{
    public const string Columns =
        """
        s.id, s.project_id AS projectId, p.key AS projectKey, s.name, s.rollover_status AS rolloverStatus,
        s.demo_work_item_id AS demoWorkItemId, i.key AS itemKey, i.title AS itemTitle, i.type AS itemType, u.name AS requestedByName,
        s.demo_video_attachment_id AS videoAttachmentId, s.demo_script_attachment_id AS scriptAttachmentId, s.demo_chapters_attachment_id AS chaptersAttachmentId,
        s.demo_thumbnail_attachment_id AS thumbnailAttachmentId, s.demo_duration_seconds AS durationSeconds, s.demo_requested_at AS requestedAt, s.demo_upload_expires_at AS uploadExpiresAt,
        s.demo_delivered_at AS deliveredAt, s.demo_blocked_message AS blockedMessage,
        s.demo_youtube_state AS youTubeState, s.demo_youtube_video_id AS youTubeVideoId, s.demo_youtube_privacy AS youTubePrivacy, s.demo_youtube_failure AS youTubeFailure,
        s.demo_youtube_warning AS youTubeWarning, s.demo_youtube_deleted_at AS youTubeDeletedAt, d.name AS youTubeDeletedByName
        """;

    public const string From = "FROM sprint s JOIN project p ON p.id = s.project_id LEFT JOIN work_item i ON i.id = s.demo_work_item_id LEFT JOIN app_user u ON u.id = s.demo_requested_by LEFT JOIN app_user d ON d.id = s.demo_youtube_deleted_by";

    public bool Closed => RolloverStatus == "decided";
}
