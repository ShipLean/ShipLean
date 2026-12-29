using ShipLean.Application.Identity;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Refs;
using ShipLean.Core;

namespace ShipLean.Application.Features.WorkItemDetails.Attachments;

// An attachment joined to its uploader, as Columns reads it. The uploader columns are null for an import with no user. The YouTube columns are those of
// the item_video row a publish_video upload points at this attachment (null for every other file, and 'none' when it had no channel to go to).
internal sealed record AttachmentRow(
    Guid Id,
    Guid WorkItemId,
    string Name,
    string ContentType,
    long SizeBytes,
    string StorageRef,
    DateTimeOffset CreatedAt,
    Guid? UploaderId,
    string? UploaderName,
    string? UploaderInitials,
    string? UploaderColour,
    string? UploaderPhotoUrl,
    string? AgentName,
    string? UploadedVia,
    int ReplacedCount,
    bool Sanitized,
    string? YouTubeState,
    string? YouTubeVideoId,
    string? YouTubePrivacy,
    string? YouTubeFailure,
    string? YouTubeWarning,
    DateTimeOffset? YouTubeDeletedAt,
    string? YouTubeDeletedByName,
    bool ScreenMockup,
    bool Design)
{
    public const string Columns =
        $"""
        a.id, a.work_item_id AS workItemId, a.name, a.content_type AS contentType, a.size_bytes AS sizeBytes, a.storage_ref AS storageRef, a.created_at AS createdAt,
        u.id AS uploaderId, u.name AS uploaderName, u.initials AS uploaderInitials, u.avatar_colour AS uploaderColour, {UserRefs.PhotoUrlSql} AS uploaderPhotoUrl,
        a.agent_name AS agentName, a.uploaded_via AS uploadedVia,
        (SELECT count(*)::int FROM attachment r WHERE r.work_item_id = a.work_item_id AND r.name = a.name AND r.archived_at IS NOT NULL) AS replacedCount,
        a.sanitized,
        v.youtube_state AS youTubeState, v.youtube_video_id AS youTubeVideoId, v.youtube_privacy AS youTubePrivacy, v.youtube_failure AS youTubeFailure,
        v.youtube_warning AS youTubeWarning, v.youtube_deleted_at AS youTubeDeletedAt, d.name AS youTubeDeletedByName, a.screen_mockup AS screenMockup, a.design
        """;

    public const string From = "FROM attachment a LEFT JOIN app_user u ON u.id = a.uploaded_by LEFT JOIN item_video v ON v.attachment_id = a.id LEFT JOIN app_user d ON d.id = v.youtube_deleted_by";

    public AttachmentDto ToDto(DateTimeOffset now, TimeZoneInfo zone)
        => new(
            Id, WorkItemId, Name, ContentType, SizeBytes,
            UploaderId is { } id ? new UserRef(id, UploaderName!, UploaderInitials!, UploaderColour!, UploaderPhotoUrl) : null,
            CreatedAt, DisplayDate.Relative(CreatedAt, now, zone), $"/api/attachments/{Id}/content",
            AttachmentKinds.Of(Name, ContentType),
            ReplacedCount,
            AgentName, UploadedVia,
            YouTubeOf(now, zone),
            ScreenMockup,
            Design);

    private AttachmentYouTubeDto? YouTubeOf(DateTimeOffset now, TimeZoneInfo zone) => YouTubeState switch
    {
        "pending" => new(AttachmentYouTubeState.Pending, null, null, null),
        "published" => new(
            AttachmentYouTubeState.Published, $"https://www.youtube.com/watch?v={Uri.EscapeDataString(YouTubeVideoId!)}",
            Enum.Parse<YouTubeVisibility>(YouTubePrivacy!, ignoreCase: true), null, YouTubeWarning),
        "failed" => new(AttachmentYouTubeState.Failed, null, null, YouTubeFailure),
        "deleted" => new(
            AttachmentYouTubeState.Deleted, null, null, null,
            DeletedLabel: $"{DisplayDate.DayAt(YouTubeDeletedAt!.Value, now, zone)} by {YouTubeDeletedByName}"),
        _ => null,
    };
}
