using Dapper;
using Npgsql;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.Videos.Visibility;

// Changes a published video's visibility on YouTube, then records the one YouTube gives. item_video.visibility is left alone: it is what publish_video asked for.
public sealed class PublishedVideoVisibility(NpgsqlDataSource dataSource, IYouTubeAccess access, IYouTubeClient client, IProjectEvents events) : IPublishedVideoVisibility
{
    private const string Gone = "The video is no longer on YouTube, so who can watch it can't be changed. delete_video records that it is gone.";
    private const string Unsure = "YouTube may have made the change anyway. Run set_video_visibility again to make sure.";

    private const string ItemVideoSql =
        """
        UPDATE item_video SET youtube_privacy = @privacy
        WHERE id = @rowId AND youtube_video_id = @videoId AND youtube_state = 'published'
        """;

    private const string SprintDemoSql =
        """
        UPDATE sprint SET demo_youtube_privacy = @privacy
        WHERE id = @rowId AND demo_youtube_video_id = @videoId AND demo_youtube_state = 'published'
        """;

    // Found by sprint and YouTube id (unique), so it also serves a demo that was remade after it was picked, whose replaced row has an id of its own.
    private const string ReplacedDemoSql =
        """
        UPDATE sprint_demo_replaced_video SET youtube_privacy = @privacy
        WHERE sprint_id = @sprintId AND youtube_video_id = @videoId AND youtube_state = 'published'
        """;

    private const string FeatureDemoSql =
        """
        UPDATE feature_demo SET youtube_privacy = @privacy
        WHERE feature_id = @rowId AND youtube_video_id = @videoId AND youtube_state = 'published'
        """;

    private const string ReplacedFeatureDemoSql =
        """
        UPDATE feature_demo_replaced_video SET youtube_privacy = @privacy
        WHERE feature_id = @featureId AND youtube_video_id = @videoId AND youtube_state = 'published'
        """;

    public async Task<YouTubeVisibility> SetAsync(PublishedVideo video, YouTubeVisibility visibility, CancellationToken cancellationToken = default)
    {
        var accessToken = await access.OpenAsync(video.ProjectId, cancellationToken);
        var given = await ChangeAsync(accessToken, video.YouTubeVideoId, visibility);
        await RecordAsync(video, given);
        await events.PublishAsync(PublishedVideoChange.Of(video));
        return given;
    }

    // From here the caller hanging up stops nothing: YouTube may already have the change, and it has to be recorded.
    private async Task<YouTubeVisibility> ChangeAsync(string accessToken, string videoId, YouTubeVisibility visibility)
    {
        try
        {
            return await client.SetPrivacyAsync(accessToken, videoId, visibility, CancellationToken.None);
        }
        catch (YouTubeFailureException failure)
        {
            throw ApiException.Conflict(failure.Kind == YouTubeFailureKind.Missing ? Gone : $"{failure.Message} {Unsure}");
        }
    }

    private async Task RecordAsync(PublishedVideo video, YouTubeVisibility given)
    {
        var values = new { rowId = video.RowId, sprintId = video.SprintId, featureId = video.FeatureId, videoId = video.YouTubeVideoId, privacy = given.ToString().ToLowerInvariant() };
        await using var connection = await dataSource.OpenConnectionAsync(CancellationToken.None);
        var saved = video.Source switch
        {
            PublishedVideoSource.ItemVideo => await connection.ExecuteAsync(ItemVideoSql, values),
            PublishedVideoSource.SprintDemo => await connection.ExecuteAsync(SprintDemoSql, values),
            PublishedVideoSource.FeatureDemo => await connection.ExecuteAsync(FeatureDemoSql, values),
            _ => 0,
        };
        if (saved == 0 && video.SprintId is not null)
        {
            saved = await connection.ExecuteAsync(ReplacedDemoSql, values);
        }

        if (saved == 0 && video.FeatureId is not null)
        {
            saved = await connection.ExecuteAsync(ReplacedFeatureDemoSql, values);
        }

        if (saved == 0)
        {
            throw ApiException.Conflict(Gone);
        }
    }
}
