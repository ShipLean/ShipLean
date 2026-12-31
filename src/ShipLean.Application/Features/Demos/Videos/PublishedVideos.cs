using System.Web;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.Demos.Upload;
using ShipLean.Application.Features.Demos.YouTube;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.Videos;

// A work item's published videos, from the five places one is recorded. The channel a video went to is not stored on it: it is the project's channel row
// that was live when the video was published (rows are archived, never removed).
public sealed class PublishedVideos(NpgsqlDataSource dataSource) : IPublishedVideos
{
    private const string ShortHost = "youtu.be";
    private static readonly string[] WatchHosts = ["youtube.com", "www.youtube.com", "m.youtube.com"];

    private const string ListSql =
        """
        WITH video AS (
            SELECT v.id AS row_id, 'ItemVideo' AS source, w.project_id, v.work_item_id AS item_id, NULL::uuid AS sprint_id, v.title AS video_title,
                   NULL::text AS project_name, NULL::text AS sprint_name, v.youtube_video_id, v.youtube_privacy, v.youtube_attempted_at AS published_at,
                   v.attachment_id, NULL::uuid AS feature_id
            FROM item_video v JOIN work_item w ON w.id = v.work_item_id
            WHERE v.work_item_id = @itemId AND v.youtube_state = 'published'
            UNION ALL
            SELECT s.id, 'SprintDemo', s.project_id, s.demo_work_item_id, s.id, NULL, p.name, s.name, s.demo_youtube_video_id, s.demo_youtube_privacy,
                   s.demo_youtube_attempted_at, s.demo_video_attachment_id, NULL
            FROM sprint s JOIN project p ON p.id = s.project_id
            WHERE s.demo_work_item_id = @itemId AND s.demo_youtube_state = 'published'
            UNION ALL
            SELECT r.id, 'ReplacedSprintDemo', s.project_id, r.work_item_id, s.id, NULL, p.name, s.name, r.youtube_video_id, r.youtube_privacy,
                   r.published_at, NULL, NULL
            FROM sprint_demo_replaced_video r JOIN sprint s ON s.id = r.sprint_id JOIN project p ON p.id = s.project_id
            WHERE r.work_item_id = @itemId AND r.youtube_state = 'published'
            UNION ALL
            SELECT d.feature_id, 'FeatureDemo', d.project_id, d.work_item_id, NULL, NULL, p.name, f.title, d.youtube_video_id, d.youtube_privacy,
                   d.youtube_attempted_at, d.video_attachment_id, d.feature_id
            FROM feature_demo d JOIN work_item f ON f.id = d.feature_id JOIN project p ON p.id = d.project_id
            WHERE d.work_item_id = @itemId AND d.youtube_state = 'published'
            UNION ALL
            SELECT r.id, 'ReplacedFeatureDemo', f.project_id, r.work_item_id, NULL, NULL, p.name, f.title, r.youtube_video_id, r.youtube_privacy,
                   r.published_at, NULL, r.feature_id
            FROM feature_demo_replaced_video r JOIN work_item f ON f.id = r.feature_id JOIN project p ON p.id = f.project_id
            WHERE r.work_item_id = @itemId AND r.youtube_state = 'published'
        )
        SELECT video.row_id AS RowId, video.source AS Source, video.project_id AS ProjectId, video.item_id AS ItemId, video.sprint_id AS SprintId,
               video.video_title AS Title, video.project_name AS ProjectName, video.sprint_name AS DemoOf, video.youtube_video_id AS YouTubeVideoId,
               video.youtube_privacy AS Privacy, video.published_at AS PublishedAt,
               EXISTS (SELECT 1 FROM attachment a WHERE a.id = video.attachment_id AND a.archived_at IS NULL) AS FileKept,
               sent.channel_title AS ChannelTitle,
               EXISTS (SELECT 1 FROM project_youtube_channel live
                       WHERE live.project_id = video.project_id AND live.archived_at IS NULL AND live.status = 'connected'
                         AND live.channel_id = sent.channel_id) AS OnConnectedChannel,
               video.feature_id AS FeatureId
        FROM video
        LEFT JOIN LATERAL (
            SELECT c.channel_id, c.channel_title FROM project_youtube_channel c
            WHERE c.project_id = video.project_id AND c.created_at <= video.published_at AND (c.archived_at IS NULL OR c.archived_at > video.published_at)
            ORDER BY c.created_at DESC
            LIMIT 1) sent ON true
        ORDER BY video.published_at DESC
        """;

    private const string PendingSql =
        """
        SELECT EXISTS (SELECT 1 FROM item_video WHERE work_item_id = @itemId AND youtube_state = 'pending')
            OR EXISTS (SELECT 1 FROM sprint WHERE demo_work_item_id = @itemId AND demo_youtube_state = 'pending')
            OR EXISTS (SELECT 1 FROM feature_demo WHERE work_item_id = @itemId AND youtube_state = 'pending')
        """;

    private sealed record Row(
        Guid RowId, string Source, Guid ProjectId, Guid ItemId, Guid? SprintId, string? Title, string? ProjectName, string? DemoOf,
        string YouTubeVideoId, string Privacy, DateTime PublishedAt, bool FileKept, string? ChannelTitle, bool OnConnectedChannel, Guid? FeatureId);

    public async Task<IReadOnlyList<PublishedVideo>> ListAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Row>(new CommandDefinition(ListSql, new { itemId }, cancellationToken: cancellationToken));
        return [.. rows.Select(From)];
    }

    public async Task<PublishedVideo> PickAsync(Guid itemId, string? video, CancellationToken cancellationToken = default)
    {
        var all = await ListAsync(itemId, cancellationToken);
        if (all.Count == 0)
        {
            throw await NoneAsync(itemId, cancellationToken);
        }

        var named = Named(all, video?.Trim());
        if (named.Count == 0)
        {
            throw ApiException.NotFound("This item has no published video by that link, id or file name.", "video");
        }

        if (named.Count > 1)
        {
            throw ApiException.Ambiguous("This item has more than one published video that fits. Name one by its link.", "video", [.. named.Select(v => v.Url)]);
        }

        var picked = named[0];
        if (!picked.OnConnectedChannel)
        {
            throw ApiException.Conflict(picked.ChannelTitle is null
                ? "ShipLean can't tell which YouTube channel the video was published to. Use YouTube Studio."
                : $"The video was published to the YouTube channel \"{picked.ChannelTitle}\", which isn't connected now. Connect that channel again or use YouTube Studio.");
        }

        return picked;
    }

    private async Task<ApiException> NoneAsync(Guid itemId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var pending = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(PendingSql, new { itemId }, cancellationToken: cancellationToken));
        return pending
            ? ApiException.Conflict("The video is still being sent to YouTube. Try again once it is published.")
            : ApiException.NotFound("This item has no video published on YouTube.");
    }

    private static IReadOnlyList<PublishedVideo> Named(IReadOnlyList<PublishedVideo> all, string? video)
    {
        if (string.IsNullOrEmpty(video))
        {
            return all;
        }

        var linked = LinkedId(video);
        return linked is not null
            ? [.. all.Where(v => v.YouTubeVideoId == linked)]
            : [.. all.Where(v => v.YouTubeVideoId == video || string.Equals(v.FileName, video, StringComparison.OrdinalIgnoreCase))];
    }

    // The video id in a youtube.com/watch or youtu.be link, with or without the scheme; null when the text is not such a link.
    private static string? LinkedId(string text)
    {
        var address = text.Contains("://", StringComparison.Ordinal) ? text : $"https://{text}";
        if (!Uri.TryCreate(address, UriKind.Absolute, out var link) || (link.Scheme != Uri.UriSchemeHttps && link.Scheme != Uri.UriSchemeHttp))
        {
            return null;
        }

        if (link.Host == ShortHost)
        {
            return link.AbsolutePath.Trim('/');
        }

        return WatchHosts.Contains(link.Host) && link.AbsolutePath == "/watch" ? HttpUtility.ParseQueryString(link.Query)["v"] : null;
    }

    private static PublishedVideo From(Row row)
    {
        var source = Enum.Parse<PublishedVideoSource>(row.Source);
        var demo = source != PublishedVideoSource.ItemVideo;
        var title = demo ? DemoYouTubeDescription.Title(row.ProjectName!, row.DemoOf!) : row.Title!;
        var fileName = source switch
        {
            PublishedVideoSource.ItemVideo => ItemVideoText.FileName(title),
            PublishedVideoSource.FeatureDemo or PublishedVideoSource.ReplacedFeatureDemo => DemoDelivery.FeatureVideoName,
            _ => DemoDelivery.VideoName,
        };
        return new PublishedVideo(
            row.RowId, source, row.ProjectId, row.ItemId, row.SprintId, title, fileName, row.YouTubeVideoId,
            Enum.Parse<YouTubeVisibility>(row.Privacy, ignoreCase: true), new DateTimeOffset(row.PublishedAt, TimeSpan.Zero), row.FileKept, row.ChannelTitle,
            row.OnConnectedChannel, row.FeatureId);
    }
}
