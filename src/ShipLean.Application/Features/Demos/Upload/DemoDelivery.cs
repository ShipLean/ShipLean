using System.Data.Common;
using System.Text;
using System.Text.Json;
using Dapper;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Demos.Upload;

// K8. The three files are staged (bytes first, no row, no connection held), then committed with the sprint's pointers in one transaction under the
// item lock, so the old files and pointers stay live unless all of it lands. A retry that revoked the token before the commit wins: the hook refuses.
public sealed class DemoDelivery(
    IAttachmentStore attachments, ITransferTokens tokens, IProjectEvents events, AttachmentLimits limits, IUsageEvents usage, TimeProvider time) : IDemoDelivery
{
    public const string VideoName = "sprint-demo.mp4";
    public const string ScriptName = "sprint-demo-script.md";
    public const string ChaptersName = "sprint-demo-chapters.json";

    private static readonly JsonSerializerOptions ChapterOptions = new(JsonSerializerDefaults.Web);

    private sealed record SprintRow(Guid Id, Guid ProjectId, string Name, string ProjectKey, string BaseUrl);

    public async Task<DemoUploadedDto> DeliverAsync(DemoDeliveryParts parts, CancellationToken cancellationToken = default)
    {
        var grant = parts.Grant;
        var source = new AttachmentSource(grant.AgentStamp, "create_sprint_demo");
        var chapters = await StageAsync(grant, ChaptersName, "application/json", new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(parts.Chapters, ChapterOptions)), source, null, cancellationToken);
        var script = await StageAsync(grant, ScriptName, "text/markdown", new MemoryStream(Encoding.UTF8.GetBytes(parts.Script)), source, null, cancellationToken);
        var video = await StageAsync(grant, VideoName, "video/mp4", parts.Video, source, limits.MaxDemoBytes, cancellationToken);

        SprintRow? sprint = null;
        await attachments.CommitStagedAsync(
            grant.WorkItemId, [chapters, script, video],
            async (transaction, token) => sprint = await PointAsync(transaction, parts, chapters.Id, script.Id, video.Id, token),
            cancellationToken);

        usage.Track(new UsageEvent(
            UsageEventNames.SprintDemoDelivered, UsageSurface.System, UsageActor.System, sprint!.ProjectId, 1, UsageOutcome.Ok,
            null, null, $"system:{nameof(DemoDelivery)}", time.GetUtcNow(),
            new Dictionary<string, object> { [UsageProps.Analytics] = parts.Chapters.Analytics ?? DemoAnalytics.NotReported }));
        await events.PublishAsync(new SprintDemoChanged(sprint.ProjectId, sprint.Id));
        return new DemoUploadedDto(
            sprint.Name, null, null, video.Id, video.SizeBytes, parts.Chapters.Chapters.Count, McpOpenUrls.SprintDemo(sprint.BaseUrl, sprint.ProjectKey, sprint.Id));
    }

    private Task<StagedAttachment> StageAsync(
        TransferGrant grant, string name, string contentType, Stream content, AttachmentSource source, long? maxBytes, CancellationToken cancellationToken)
        => attachments.StageAsync(grant.WorkItemId, name, contentType, content, source, maxBytes, cancellationToken);

    // Remembers the old demo's YouTube video before the pointer write forgets it, so it can still be deleted. The sprint row is locked first, whatever its
    // state, so nothing that writes the video (a publish, a delete) can land between this copy and the clear.
    private static async Task KeepOldVideoAsync(DbTransaction transaction, Guid itemId, CancellationToken cancellationToken)
    {
        await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            "SELECT id FROM sprint WHERE demo_work_item_id = @itemId FOR UPDATE", new { itemId }, transaction, cancellationToken: cancellationToken));
        await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO sprint_demo_replaced_video (id, sprint_id, work_item_id, youtube_video_id, youtube_privacy, youtube_state, published_at,
                youtube_deleted_at, youtube_deleted_by, youtube_deleted_agent)
            SELECT @id, id, demo_work_item_id, demo_youtube_video_id, demo_youtube_privacy, demo_youtube_state, demo_youtube_attempted_at,
                demo_youtube_deleted_at, demo_youtube_deleted_by, demo_youtube_deleted_agent
            FROM sprint
            WHERE demo_work_item_id = @itemId AND demo_youtube_state IN ('published', 'deleted')
            """,
            new { id = Guid.CreateVersion7(), itemId }, transaction, cancellationToken: cancellationToken));
    }

    // Runs on the commit's transaction, after the item row lock. Zero rows (the sprint no longer points at this item) throws, so every new row rolls back.
    private async Task<SprintRow> PointAsync(DbTransaction transaction, DemoDeliveryParts parts, Guid chaptersId, Guid scriptId, Guid videoId, CancellationToken cancellationToken)
    {
        if (await tokens.IsRevokedAsync(parts.Token, transaction, cancellationToken))
        {
            throw ApiException.NotFound("That upload link is not valid.");
        }

        await KeepOldVideoAsync(transaction, parts.Grant.WorkItemId, cancellationToken);
        var row = await transaction.Connection!.QuerySingleOrDefaultAsync<SprintRow>(new CommandDefinition(
            """
            UPDATE sprint s SET
                demo_video_attachment_id = @videoId,
                demo_script_attachment_id = @scriptId,
                demo_chapters_attachment_id = @chaptersId,
                demo_duration_seconds = @duration,
                demo_delivered_at = now(),
                demo_upload_expires_at = NULL,
                demo_youtube_state = CASE WHEN EXISTS (
                    SELECT 1 FROM project_youtube_channel c WHERE c.project_id = s.project_id AND c.status = 'connected' AND c.archived_at IS NULL)
                    THEN 'pending' ELSE 'none' END,
                demo_youtube_video_id = NULL,
                demo_youtube_privacy = NULL,
                demo_youtube_failure = NULL,
                demo_youtube_attempted_at = NULL,
                demo_youtube_deleted_at = NULL,
                demo_youtube_deleted_by = NULL,
                demo_youtube_deleted_agent = NULL
            WHERE s.demo_work_item_id = @itemId
            RETURNING s.id AS Id, s.project_id AS ProjectId, s.name AS Name,
                (SELECT p.key FROM project p WHERE p.id = s.project_id) AS ProjectKey,
                (SELECT i.base_url FROM instance_settings i LIMIT 1) AS BaseUrl
            """,
            new { videoId, scriptId, chaptersId, duration = parts.Chapters.DurationSeconds, itemId = parts.Grant.WorkItemId }, transaction, cancellationToken: cancellationToken));
        return row ?? throw new InvalidOperationException("No sprint points at this demo item, so the delivery can't move its pointers.");
    }
}
