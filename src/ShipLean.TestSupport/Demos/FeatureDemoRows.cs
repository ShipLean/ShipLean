using Dapper;
using Npgsql;
using ShipLean.TestSupport.Builders;

namespace ShipLean.TestSupport.Demos;

// Rows of a Feature's demo in each state, written directly. Each state method starts from a Feature with no demo row, or from one an earlier method
// left, and returns it with the hidden item set where the state has one. The files are attachment rows with no bytes in the blob store. A test that
// wants the Feature reopened moves the Feature itself; sprints on or off is the project's own setting.
public static class FeatureDemoRows
{
    // A Feature in a completed state, finished at the given time (now by default).
    public static async Task<FeatureDemoArranged> FinishedFeatureAsync(
        NpgsqlConnection connection, Guid projectId, string title = "Guest checkout", DateTimeOffset? finishedAt = null)
    {
        var id = await new WorkItemBuilder(projectId).WithType("feature").WithTitle(title).InsertAsync(connection);
        var key = await connection.QuerySingleAsync<string>(
            """
            UPDATE work_item SET state_changed_at = @at, state_id = (
                SELECT s.id FROM state s WHERE s.project_id = @projectId AND s.type = 'feature' AND s.category = 'completed' ORDER BY s.sort_order LIMIT 1)
            WHERE id = @id RETURNING key
            """,
            new { id, projectId, at = (finishedAt ?? Now()).ToUniversalTime() });
        return new FeatureDemoArranged(projectId, id, key);
    }

    // Asked for and started: the request is written and the upload link is valid until a day after it.
    public static async Task<FeatureDemoArranged> RequestedAsync(
        NpgsqlConnection connection, FeatureDemoArranged feature, string via = "button", Guid? requestedBy = null, DateTimeOffset? requestedAt = null)
    {
        var demo = await WithItemAsync(connection, feature);
        var at = (requestedAt ?? Now()).ToUniversalTime();
        await connection.ExecuteAsync(
            """
            INSERT INTO feature_demo (feature_id, work_item_id, project_id, requested_by, requested_via, requested_at, upload_expires_at)
            VALUES (@featureId, @itemId, @projectId, @by, @via, @at, @expires)
            ON CONFLICT (feature_id) DO UPDATE SET work_item_id = @itemId, requested_by = @by, requested_via = @via, requested_at = @at,
                upload_expires_at = @expires, blocked_message = NULL, waits_for_analysis = false
            """,
            new { featureId = demo.FeatureId, itemId = demo.ItemId, projectId = demo.ProjectId, by = requestedBy ?? SeedIds.Users.Joel, via, at, expires = at.AddDays(1) });
        return demo;
    }

    // Asked for before there was an analysis. No upload link yet.
    public static async Task<FeatureDemoArranged> WaitingAsync(NpgsqlConnection connection, FeatureDemoArranged feature, string message)
    {
        var demo = await RequestedAsync(connection, feature);
        await connection.ExecuteAsync(
            "UPDATE feature_demo SET waits_for_analysis = true, blocked_message = @message, upload_expires_at = NULL WHERE feature_id = @id",
            new { message, id = demo.FeatureId });
        return demo;
    }

    // Released and refused, such as when the requester has left.
    public static async Task<FeatureDemoArranged> BlockedAsync(NpgsqlConnection connection, FeatureDemoArranged feature, string message)
    {
        var demo = await RequestedAsync(connection, feature);
        await connection.ExecuteAsync(
            "UPDATE feature_demo SET blocked_message = @message, upload_expires_at = NULL WHERE feature_id = @id", new { message, id = demo.FeatureId });
        return demo;
    }

    // An agent is at work: a live session on the hidden item.
    public static async Task<FeatureDemoArranged> WorkingAsync(NpgsqlConnection connection, FeatureDemoArranged feature)
    {
        var demo = await RequestedAsync(connection, feature);
        await SessionAsync(connection, demo, "working");
        return demo;
    }

    // The session ended and no video came.
    public static async Task<FeatureDemoArranged> FailedAsync(NpgsqlConnection connection, FeatureDemoArranged feature, string state = "completed")
    {
        var demo = await RequestedAsync(connection, feature, requestedAt: Now().AddMinutes(-5));
        await SessionAsync(connection, demo, state);
        return demo;
    }

    // Delivered: video, script and chapters on the hidden item, and no upload link.
    public static async Task<FeatureDemoArranged> ReadyAsync(
        NpgsqlConnection connection, FeatureDemoArranged feature, DateTimeOffset? deliveredAt = null, decimal durationSeconds = 252m)
    {
        var delivered = (deliveredAt ?? Now()).ToUniversalTime();
        var demo = await RequestedAsync(connection, feature, requestedAt: delivered.AddHours(-1));
        var video = await FileAsync(connection, demo, "feature-demo.mp4", "video/mp4");
        var script = await FileAsync(connection, demo, "feature-demo-script.md", "text/markdown");
        var chapters = await FileAsync(connection, demo, "feature-demo-chapters.json", "application/json");
        await connection.ExecuteAsync(
            """
            UPDATE feature_demo SET video_attachment_id = @video, script_attachment_id = @script, chapters_attachment_id = @chapters,
                duration_seconds = @durationSeconds, delivered_at = @delivered, upload_expires_at = NULL
            WHERE feature_id = @id
            """,
            new { video, script, chapters, durationSeconds, delivered, id = demo.FeatureId });
        return demo;
    }

    // A YouTube video a remake replaced. The demo must have its hidden item.
    public static async Task ReplacedVideoAsync(NpgsqlConnection connection, FeatureDemoArranged demo, string youTubeVideoId, string state = "published")
        => await connection.ExecuteAsync(
            """
            INSERT INTO feature_demo_replaced_video (id, feature_id, work_item_id, youtube_video_id, youtube_privacy, youtube_state, published_at)
            VALUES (@id, @featureId, @itemId, @youTubeVideoId, 'unlisted', @state, @at)
            """,
            new { id = Guid.CreateVersion7(), featureId = demo.FeatureId, itemId = demo.ItemId, youTubeVideoId, state, at = Now() });

    private static DateTimeOffset Now() => TimeProvider.System.GetUtcNow();

    private static async Task<FeatureDemoArranged> WithItemAsync(NpgsqlConnection connection, FeatureDemoArranged feature)
    {
        if (feature.ItemId is not null)
        {
            return feature;
        }

        var title = await connection.QuerySingleAsync<string>("SELECT title FROM work_item WHERE id = @id", new { id = feature.FeatureId });
        var itemId = await new WorkItemBuilder(feature.ProjectId).WithType("bau").WithTitle($"{title} demo").InsertAsync(connection);
        return feature with { ItemId = itemId };
    }

    private static async Task SessionAsync(NpgsqlConnection connection, FeatureDemoArranged demo, string state)
    {
        var connectionId = await AgentSessionSeeds.InsertConnectionAsync(connection);
        await new AgentSessionSeeds(demo.ItemId, connectionId).WithState(state).InsertAsync(connection);
    }

    private static async Task<Guid> FileAsync(NpgsqlConnection connection, FeatureDemoArranged demo, string name, string contentType)
    {
        var id = Guid.CreateVersion7();
        await connection.ExecuteAsync(
            """
            INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at)
            VALUES (@id, @itemId, @name, @contentType, 1, @storageRef, @user, @at)
            """,
            new { id, itemId = demo.ItemId, name, contentType, storageRef = $"feature-demos/{id:N}", user = SeedIds.Users.Joel, at = Now() });
        return id;
    }
}
