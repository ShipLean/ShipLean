using Dapper;
using Npgsql;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.Videos;

// The rows behind a published video, for tests of what ShipLean does with one. It writes rows as the publishers and a delivery leave them, and checks nothing.
// publishedAt is the publishers' attempt stamp: left out it is now, which also keeps the hosted publisher off a pending row.
internal static class PublishedVideoRows
{
    public enum Attached
    {
        None,
        Live,
        Archived,
    }

    // Who deleted a video, through which agent and when; needed for a row in the 'deleted' state.
    public sealed record Deletion(Guid By, string? Agent, DateTimeOffset At);

    // A connected channel. archivedAt is when it was disconnected or replaced; a project has one row without it.
    public static async Task<Guid> InsertChannelAsync(
        NpgsqlConnection connection, Guid projectId, string channelId, string title, string protectedToken, DateTimeOffset createdAt, DateTimeOffset? archivedAt = null)
    {
        var id = Guid.NewGuid();
        await connection.ExecuteAsync(
            """
            INSERT INTO project_youtube_channel (id, project_id, status, channel_id, channel_title, visibility, refresh_token, connected_by, created_at, archived_at)
            VALUES (@id, @projectId, 'connected', @channelId, @title, 'unlisted', @protectedToken, @user, @createdAt, @archivedAt)
            """,
            new { id, projectId, channelId, title, protectedToken, user = SeedIds.Users.Joel, createdAt, archivedAt });
        return id;
    }

    // An item holds one live attachment of a name, so of two videos with one title only one can be Live, as publish_video leaves them.
    public static async Task<(Guid Id, Guid? AttachmentId)> InsertItemVideoAsync(
        NpgsqlConnection connection, Guid itemId, string state = "published", string? youTubeVideoId = null, string? privacy = "unlisted",
        DateTimeOffset? publishedAt = null, string title = "Saved cards", Attached attached = Attached.Live, Deletion? deletion = null)
    {
        var id = Guid.NewGuid();
        var attachmentId = await InsertAttachmentAsync(connection, itemId, $"{title}.mp4", attached);
        await connection.ExecuteAsync(
            """
            INSERT INTO item_video (id, work_item_id, title, description, attachment_id, requested_by, youtube_state, youtube_video_id, youtube_privacy,
                youtube_attempted_at, youtube_deleted_at, youtube_deleted_by, youtube_deleted_agent)
            VALUES (@id, @itemId, @title, '', @attachmentId, @user, @state, @youTubeVideoId, @privacy, @attemptedAt, @deletedAt, @deletedBy, @deletedAgent)
            """,
            new
            {
                id, itemId, title, attachmentId, user = SeedIds.Users.Joel, state, youTubeVideoId, privacy,
                attemptedAt = publishedAt ?? TimeProvider.System.GetUtcNow(), deletedAt = deletion?.At, deletedBy = deletion?.By, deletedAgent = deletion?.Agent,
            });
        return (id, attachmentId);
    }

    // A sprint of the project with its demo item (demoItemId, or a new task) and the demo's YouTube state.
    public static async Task<(Guid SprintId, Guid ItemId, Guid? AttachmentId)> InsertSprintDemoAsync(
        NpgsqlConnection connection, Guid projectId, Guid? demoItemId = null, string state = "published", string? youTubeVideoId = null, string? privacy = "unlisted",
        DateTimeOffset? publishedAt = null, string? sprintName = null, Attached attached = Attached.Live, Deletion? deletion = null)
    {
        var sprintId = Guid.NewGuid();
        var itemId = demoItemId ?? await new WorkItemBuilder(projectId).WithType("task").InsertAsync(connection);
        var attachmentId = await InsertAttachmentAsync(connection, itemId, "sprint-demo.mp4", attached);
        await connection.ExecuteAsync(
            """
            INSERT INTO sprint (id, project_id, name, start_date, end_date, demo_work_item_id, demo_video_attachment_id, demo_youtube_state, demo_youtube_video_id,
                demo_youtube_privacy, demo_youtube_attempted_at, demo_youtube_deleted_at, demo_youtube_deleted_by, demo_youtube_deleted_agent)
            VALUES (@sprintId, @projectId, @name, DATE '2031-01-01', DATE '2031-01-14', @itemId, @attachmentId, @state, @youTubeVideoId,
                @privacy, @attemptedAt, @deletedAt, @deletedBy, @deletedAgent)
            """,
            new
            {
                sprintId, projectId, name = sprintName ?? $"Sprint {sprintId:N}", itemId, attachmentId, state, youTubeVideoId, privacy,
                attemptedAt = publishedAt ?? TimeProvider.System.GetUtcNow(), deletedAt = deletion?.At, deletedBy = deletion?.By, deletedAgent = deletion?.Agent,
            });
        return (sprintId, itemId, attachmentId);
    }

    // A demo video that a delivery replaced. state is 'published' or 'deleted'.
    public static async Task<Guid> InsertReplacedDemoAsync(
        NpgsqlConnection connection, Guid sprintId, Guid demoItemId, string youTubeVideoId, string state = "published", string? privacy = "unlisted",
        DateTimeOffset? publishedAt = null, Deletion? deletion = null)
    {
        var id = Guid.NewGuid();
        await connection.ExecuteAsync(
            """
            INSERT INTO sprint_demo_replaced_video (id, sprint_id, work_item_id, youtube_video_id, youtube_privacy, youtube_state, published_at,
                youtube_deleted_at, youtube_deleted_by, youtube_deleted_agent)
            VALUES (@id, @sprintId, @demoItemId, @youTubeVideoId, @privacy, @state, @attemptedAt, @deletedAt, @deletedBy, @deletedAgent)
            """,
            new
            {
                id, sprintId, demoItemId, youTubeVideoId, privacy, state, attemptedAt = publishedAt ?? TimeProvider.System.GetUtcNow(),
                deletedAt = deletion?.At, deletedBy = deletion?.By, deletedAgent = deletion?.Agent,
            });
        return id;
    }

    private static async Task<Guid?> InsertAttachmentAsync(NpgsqlConnection connection, Guid itemId, string name, Attached attached)
    {
        if (attached == Attached.None)
        {
            return null;
        }

        var id = Guid.NewGuid();
        await connection.ExecuteAsync(
            """
            INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at, archived_at)
            VALUES (@id, @itemId, @name, 'video/mp4', 1, @storageRef, @user, now(), CASE WHEN @archived THEN now() END)
            """,
            new { id, itemId, name, storageRef = $"published-videos/{id:N}", user = SeedIds.Users.Joel, archived = attached == Attached.Archived });
        return id;
    }
}
