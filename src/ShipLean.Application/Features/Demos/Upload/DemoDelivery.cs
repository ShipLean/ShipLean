using System.Data.Common;
using System.Text;
using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Demos.Upload;

// K8. The three files are staged (bytes first, no row, no connection held), then committed with their owner's pointers (a sprint's, or a Feature's
// feature_demo row) in one transaction under the item lock, so the old files and pointers stay live unless all of it lands. A retry that revoked the
// token before the commit wins: the hook refuses. Locks: the hidden item, then the owner's row.
public sealed class DemoDelivery(
    IAttachmentStore attachments, ITransferTokens tokens, IProjectEvents events, AttachmentLimits limits, IUsageEvents usage, TimeProvider time,
    NpgsqlDataSource dataSource) : IDemoDelivery
{
    public const string VideoName = "sprint-demo.mp4";
    public const string ScriptName = "sprint-demo-script.md";
    public const string ChaptersName = "sprint-demo-chapters.json";
    public const string FeatureVideoName = "feature-demo.mp4";
    private const string FeatureScriptName = "feature-demo-script.md";
    private const string FeatureChaptersName = "feature-demo-chapters.json";

    private static readonly JsonSerializerOptions ChapterOptions = new(JsonSerializerDefaults.Web);

    private sealed record SprintRow(Guid Id, Guid ProjectId, string Name, string ProjectKey, string BaseUrl);

    private sealed record FeatureRow(Guid Id, Guid ProjectId, string Key, string Title, string ProjectKey, string BaseUrl);

    private sealed record FileNames(string Video, string Script, string Chapters, string Tool);

    // Repoints the demo's owner on the commit's transaction.
    private delegate Task Point(DbTransaction transaction, Guid chaptersId, Guid scriptId, Guid videoId, CancellationToken cancellationToken);

    public async Task<DemoUploadedDto> DeliverAsync(DemoDeliveryParts parts, CancellationToken cancellationToken = default)
        => await IsFeatureDemoAsync(parts.Grant.WorkItemId, cancellationToken)
            ? await DeliverFeatureAsync(parts, cancellationToken)
            : await DeliverSprintAsync(parts, cancellationToken);

    private async Task<DemoUploadedDto> DeliverSprintAsync(DemoDeliveryParts parts, CancellationToken cancellationToken)
    {
        SprintRow? sprint = null;
        var video = await LandAsync(
            parts, new FileNames(VideoName, ScriptName, ChaptersName, "create_sprint_demo"),
            async (transaction, chaptersId, scriptId, videoId, token) => sprint = await PointAsync(transaction, parts, chaptersId, scriptId, videoId, token),
            cancellationToken);

        Track(UsageEventNames.SprintDemoDelivered, sprint!.ProjectId, parts.Chapters);
        await events.PublishAsync(new SprintDemoChanged(sprint.ProjectId, sprint.Id));
        return new DemoUploadedDto(
            sprint.Name, null, null, video.Id, video.SizeBytes, parts.Chapters.Chapters.Count, McpOpenUrls.SprintDemo(sprint.BaseUrl, sprint.ProjectKey, sprint.Id));
    }

    // Lands whatever the sprints setting and the Feature's state are now: the video was asked for, and is made.
    private async Task<DemoUploadedDto> DeliverFeatureAsync(DemoDeliveryParts parts, CancellationToken cancellationToken)
    {
        FeatureRow? feature = null;
        var video = await LandAsync(
            parts, new FileNames(FeatureVideoName, FeatureScriptName, FeatureChaptersName, "create_feature_demo"),
            async (transaction, chaptersId, scriptId, videoId, token) => feature = await PointFeatureAsync(transaction, parts, chaptersId, scriptId, videoId, token),
            cancellationToken);

        Track(UsageEventNames.FeatureDemoDelivered, feature!.ProjectId, parts.Chapters);
        await events.PublishAsync(new FeatureDemoChanged(feature.ProjectId, feature.Id));
        return new DemoUploadedDto(
            null, feature.Key, feature.Title, video.Id, video.SizeBytes, parts.Chapters.Chapters.Count,
            McpOpenUrls.FeatureDemo(feature.BaseUrl, feature.ProjectKey, feature.Key));
    }

    // An item's owner never changes, so this can be read before the files are staged.
    private async Task<bool> IsFeatureDemoAsync(Guid itemId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM feature_demo WHERE work_item_id = @itemId)", new { itemId }, cancellationToken: cancellationToken));
    }

    // Stages the three files and commits them with the owner's pointers. Returns the video.
    // TODO: parts.Thumbnail is ignored until it is staged here too and the owner's thumbnail column points at it.
    private async Task<StagedAttachment> LandAsync(DemoDeliveryParts parts, FileNames names, Point point, CancellationToken cancellationToken)
    {
        var grant = parts.Grant;
        var source = new AttachmentSource(grant.AgentStamp, names.Tool);
        var chapters = await StageAsync(grant, names.Chapters, "application/json", new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(parts.Chapters, ChapterOptions)), source, null, cancellationToken);
        var script = await StageAsync(grant, names.Script, "text/markdown", new MemoryStream(Encoding.UTF8.GetBytes(parts.Script)), source, null, cancellationToken);
        var video = await StageAsync(grant, names.Video, "video/mp4", parts.Video, source, limits.MaxDemoBytes, cancellationToken);

        await attachments.CommitStagedAsync(
            grant.WorkItemId, [chapters, script, video],
            async (transaction, token) =>
            {
                if (await tokens.IsRevokedAsync(parts.Token, transaction, token))
                {
                    throw ApiException.NotFound("That upload link is not valid.");
                }

                await point(transaction, chapters.Id, script.Id, video.Id, token);
            },
            cancellationToken);
        return video;
    }

    private void Track(string eventName, Guid projectId, DemoChaptersJson chapters)
        => usage.Track(new UsageEvent(
            eventName, UsageSurface.System, UsageActor.System, projectId, 1, UsageOutcome.Ok,
            null, null, $"system:{nameof(DemoDelivery)}", time.GetUtcNow(),
            new Dictionary<string, object> { [UsageProps.Analytics] = chapters.Analytics ?? DemoAnalytics.NotReported }));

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
    private static async Task<SprintRow> PointAsync(DbTransaction transaction, DemoDeliveryParts parts, Guid chaptersId, Guid scriptId, Guid videoId, CancellationToken cancellationToken)
    {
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

    // As KeepOldVideoAsync, for a Feature's demo.
    private static async Task KeepOldFeatureVideoAsync(DbTransaction transaction, Guid itemId, CancellationToken cancellationToken)
    {
        await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            "SELECT feature_id FROM feature_demo WHERE work_item_id = @itemId FOR UPDATE", new { itemId }, transaction, cancellationToken: cancellationToken));
        await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO feature_demo_replaced_video (id, feature_id, work_item_id, youtube_video_id, youtube_privacy, youtube_state, published_at,
                youtube_deleted_at, youtube_deleted_by, youtube_deleted_agent)
            SELECT @id, feature_id, work_item_id, youtube_video_id, youtube_privacy, youtube_state, youtube_attempted_at,
                youtube_deleted_at, youtube_deleted_by, youtube_deleted_agent
            FROM feature_demo
            WHERE work_item_id = @itemId AND youtube_state IN ('published', 'deleted')
            """,
            new { id = Guid.CreateVersion7(), itemId }, transaction, cancellationToken: cancellationToken));
    }

    // A request held for its analysis keeps waiting, but its message must not show over the new video. delivered_at is on the clock requested_at is on.
    private async Task<FeatureRow> PointFeatureAsync(
        DbTransaction transaction, DemoDeliveryParts parts, Guid chaptersId, Guid scriptId, Guid videoId, CancellationToken cancellationToken)
    {
        await KeepOldFeatureVideoAsync(transaction, parts.Grant.WorkItemId, cancellationToken);
        var row = await transaction.Connection!.QuerySingleOrDefaultAsync<FeatureRow>(new CommandDefinition(
            """
            UPDATE feature_demo d SET
                video_attachment_id = @videoId,
                script_attachment_id = @scriptId,
                chapters_attachment_id = @chaptersId,
                duration_seconds = @duration,
                delivered_at = @now,
                upload_expires_at = NULL,
                blocked_message = NULL,
                youtube_state = CASE WHEN EXISTS (
                    SELECT 1 FROM project_youtube_channel c WHERE c.project_id = d.project_id AND c.status = 'connected' AND c.archived_at IS NULL)
                    THEN 'pending' ELSE 'none' END,
                youtube_video_id = NULL,
                youtube_privacy = NULL,
                youtube_failure = NULL,
                youtube_attempted_at = NULL,
                youtube_deleted_at = NULL,
                youtube_deleted_by = NULL,
                youtube_deleted_agent = NULL
            FROM work_item f JOIN project p ON p.id = f.project_id
            WHERE d.work_item_id = @itemId AND f.id = d.feature_id
            RETURNING d.feature_id AS Id, d.project_id AS ProjectId, f.key AS Key, f.title AS Title, p.key AS ProjectKey,
                (SELECT i.base_url FROM instance_settings i LIMIT 1) AS BaseUrl
            """,
            new
            {
                videoId, scriptId, chaptersId, duration = parts.Chapters.DurationSeconds, now = time.GetUtcNow(), itemId = parts.Grant.WorkItemId,
            },
            transaction, cancellationToken: cancellationToken));
        return row ?? throw new InvalidOperationException("No Feature points at this demo item, so the delivery can't move its pointers.");
    }
}
