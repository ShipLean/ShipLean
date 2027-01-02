using ShipLean.Application.Features.Demos.Reads;
using ShipLean.Contracts.Refs;

namespace ShipLean.Application.Features.Demos.Feature.Reads;

// A Feature with its feature_demo row, if it has one. VideoAttachmentId is set only for a live file of the demo's own item. The one place
// feature_demo is named for reading.
internal sealed record FeatureDemoRow(
    Guid Id,
    Guid ProjectId,
    string ProjectKey,
    string Key,
    string Title,
    Guid StateId,
    string StateName,
    string StateCategory,
    DateTimeOffset StateChangedAt,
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
    bool WaitsForAnalysis,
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
        w.id, w.project_id AS projectId, p.key AS projectKey, w.key, w.title, st.id AS stateId, st.name AS stateName, st.category AS stateCategory,
        w.state_changed_at AS stateChangedAt, d.work_item_id AS demoWorkItemId, i.key AS itemKey, i.title AS itemTitle, i.type AS itemType,
        u.name AS requestedByName, v.id AS videoAttachmentId, d.script_attachment_id AS scriptAttachmentId, d.chapters_attachment_id AS chaptersAttachmentId,
        d.thumbnail_attachment_id AS thumbnailAttachmentId, d.duration_seconds AS durationSeconds, d.requested_at AS requestedAt, d.upload_expires_at AS uploadExpiresAt, d.delivered_at AS deliveredAt,
        d.blocked_message AS blockedMessage, COALESCE(d.waits_for_analysis, false) AS waitsForAnalysis,
        COALESCE(d.youtube_state, 'none') AS youTubeState, d.youtube_video_id AS youTubeVideoId, d.youtube_privacy AS youTubePrivacy,
        d.youtube_failure AS youTubeFailure, d.youtube_warning AS youTubeWarning, d.youtube_deleted_at AS youTubeDeletedAt, x.name AS youTubeDeletedByName
        """;

    public const string From =
        """
        FROM work_item w
        JOIN project p ON p.id = w.project_id
        JOIN state st ON st.id = w.state_id
        LEFT JOIN feature_demo d ON d.feature_id = w.id
        LEFT JOIN work_item i ON i.id = d.work_item_id
        LEFT JOIN app_user u ON u.id = d.requested_by
        LEFT JOIN app_user x ON x.id = d.youtube_deleted_by
        LEFT JOIN attachment v ON v.id = d.video_attachment_id AND v.work_item_id = d.work_item_id AND v.archived_at IS NULL
        """;

    public StateCategory Category => Enum.Parse<StateCategory>(StateCategory, ignoreCase: true);

    public bool Completed => Category == Contracts.Refs.StateCategory.Completed;

    public bool HasVideo => VideoAttachmentId is not null;

    // There is a video, and the Feature has been reopened since it was delivered.
    public bool FromBeforeReopen => HasVideo && (!Completed || StateChangedAt > DeliveredAt);
}
