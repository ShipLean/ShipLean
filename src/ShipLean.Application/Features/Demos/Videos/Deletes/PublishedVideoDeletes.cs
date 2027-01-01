using Dapper;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.Videos.Deletes;

// YouTube first, then the row. Every write names the YouTube id and wants the state 'published', so it never marks a newer video or rewrites who deleted one.
public sealed class PublishedVideoDeletes(
    NpgsqlDataSource dataSource, IYouTubeAccess access, IYouTubeClient client, ICurrentUser currentUser, IProjectEvents events, TimeProvider time)
    : IPublishedVideoDeletes
{
    private const string MarkItemVideoSql =
        """
        UPDATE item_video SET youtube_state = 'deleted', youtube_deleted_at = @at, youtube_deleted_by = @by, youtube_deleted_agent = @agent
        WHERE id = @rowId AND youtube_video_id = @videoId AND youtube_state = 'published'
        """;

    private const string MarkSprintDemoSql =
        """
        UPDATE sprint SET demo_youtube_state = 'deleted', demo_youtube_deleted_at = @at, demo_youtube_deleted_by = @by, demo_youtube_deleted_agent = @agent
        WHERE id = @rowId AND demo_youtube_video_id = @videoId AND demo_youtube_state = 'published'
        """;

    // rowId is the replaced video's own id, or the sprint's when its demo was remade after the video was picked.
    private const string MarkReplacedDemoSql =
        """
        UPDATE sprint_demo_replaced_video SET youtube_state = 'deleted', youtube_deleted_at = @at, youtube_deleted_by = @by, youtube_deleted_agent = @agent
        WHERE (id = @rowId OR sprint_id = @rowId) AND youtube_video_id = @videoId AND youtube_state = 'published'
        """;

    private const string MarkFeatureDemoSql =
        """
        UPDATE feature_demo SET youtube_state = 'deleted', youtube_deleted_at = @at, youtube_deleted_by = @by, youtube_deleted_agent = @agent
        WHERE feature_id = @rowId AND youtube_video_id = @videoId AND youtube_state = 'published'
        """;

    // rowId as above, with the Feature's id for a demo remade after the video was picked.
    private const string MarkReplacedFeatureDemoSql =
        """
        UPDATE feature_demo_replaced_video SET youtube_state = 'deleted', youtube_deleted_at = @at, youtube_deleted_by = @by, youtube_deleted_agent = @agent
        WHERE (id = @rowId OR feature_id = @rowId) AND youtube_video_id = @videoId AND youtube_state = 'published'
        """;

    public async Task<bool> DeleteAsync(PublishedVideo video, string? agentStamp, CancellationToken cancellationToken = default)
    {
        var token = await access.OpenAsync(video.ProjectId, cancellationToken);

        // From here a caller who hangs up stops nothing: a video YouTube has deleted must not stay recorded as published.
        var missing = await DeleteOnYouTubeAsync(token, video.YouTubeVideoId);
        var marked = await MarkAsync(video, agentStamp);

        await events.PublishAsync(PublishedVideoChange.Of(video));

        // No row left to mark: another delete finished first.
        return missing || !marked;
    }

    // True when YouTube had no such video.
    private async Task<bool> DeleteOnYouTubeAsync(string token, string videoId)
    {
        try
        {
            await client.DeleteAsync(token, videoId, CancellationToken.None);
            return false;
        }
        catch (YouTubeFailureException failure) when (failure.Kind == YouTubeFailureKind.Missing)
        {
            return true;
        }
        catch (YouTubeFailureException failure)
        {
            throw ApiException.Conflict(failure.Message);
        }
    }

    private async Task<bool> MarkAsync(PublishedVideo video, string? agentStamp)
    {
        await using var connection = await dataSource.OpenConnectionAsync(CancellationToken.None);
        var values = new { rowId = video.RowId, videoId = video.YouTubeVideoId, at = time.GetUtcNow(), by = currentUser.Id, agent = agentStamp };
        // remadeSql: a current demo may have been remade since it was picked, which moved the video to the replaced table.
        var (sql, remadeSql) = video.Source switch
        {
            PublishedVideoSource.ItemVideo => (MarkItemVideoSql, null),
            PublishedVideoSource.SprintDemo => (MarkSprintDemoSql, MarkReplacedDemoSql),
            PublishedVideoSource.ReplacedSprintDemo => (MarkReplacedDemoSql, null),
            PublishedVideoSource.FeatureDemo => (MarkFeatureDemoSql, MarkReplacedFeatureDemoSql),
            _ => (MarkReplacedFeatureDemoSql, (string?)null),
        };
        if (await connection.ExecuteAsync(sql, values) > 0)
        {
            return true;
        }

        return remadeSql is not null && await connection.ExecuteAsync(remadeSql, values) > 0;
    }
}
