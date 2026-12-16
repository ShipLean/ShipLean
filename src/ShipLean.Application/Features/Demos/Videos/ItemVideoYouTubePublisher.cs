using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.Demos.YouTube;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Demos.Videos;

// The hosted loop that forwards videos published from work items (publish_video) to YouTube, every 30 seconds, as DemoYouTubePublisher does for sprint
// demos: a pass claims one pending video at a time with FOR UPDATE SKIP LOCKED and stamps its attempt; a stamp older than the lease means the runner that
// took it died. A video that asked for a thumbnail is not claimed until the thumbnail lands or its link expires, so it never goes out with YouTube's own frame
// while one is on its way. The send itself is YouTubeSend's; the thumbnail and the playlist follow it, and a failure of either is a warning on the published video,
// never a failed send. This has been exercised against the fake and the stub, not against Google.
public sealed class ItemVideoYouTubePublisher(
    NpgsqlDataSource dataSource, IServiceScopeFactory scopes, IProjectEvents events, IUsageEvents usage, TimeProvider time, ILogger<ItemVideoYouTubePublisher> logger)
    : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan ReleaseLimit = TimeSpan.FromSeconds(10);
    private const string UnknownFailure = "ShipLean could not send the video to YouTube. Try again.";
    private const string VideoGone = "The video is no longer on the work item, so there is nothing to send to YouTube. Publish it again.";

    private sealed record Claimed(
        Guid Id, Guid ProjectId, Guid ItemId, string Title, string Description, string? Visibility, Guid? AttachmentId,
        Array Tags, string? CategoryId, string? Language, string? PlaylistId, bool ThumbnailAsked, Guid? ThumbnailAttachmentId);

    // What followed a published send: whether the thumbnail and the playlist stuck, and what to tell the person about either that didn't.
    private sealed record Extras(bool Thumbnail, bool Playlist, string? Warning);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, time);
        try
        {
            do
            {
                await PassAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    // Forwards every pending video that is due and returns how many were published. A failure of one is recorded on it and does not stop the rest.
    public async Task<int> PublishDueAsync(CancellationToken cancellationToken = default)
    {
        var published = 0;
        while (await ClaimAsync(cancellationToken) is { } claimed)
        {
            try
            {
                if (await ForwardAsync(claimed, cancellationToken))
                {
                    published++;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await ReleaseAsync(claimed);
                throw;
            }
            catch (Exception failed)
            {
                // Whatever went wrong, the video must not be picked up again by itself: it ends failed, and a person retries it.
                logger.LogError(failed, "Forwarding item video {VideoId} to YouTube failed", claimed.Id);
                await FinishAsync(claimed, "failed", UnknownFailure, null, null, null, cancellationToken);
            }
        }

        return published;
    }

    private async Task PassAsync(CancellationToken stoppingToken)
    {
        try
        {
            await PublishDueAsync(stoppingToken);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Forwarding item videos to YouTube failed");
        }
    }

    private async Task<Claimed?> ClaimAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Claimed>(new CommandDefinition(
            """
            UPDATE item_video v SET youtube_attempted_at = @now
            WHERE v.id = (
                SELECT d.id FROM item_video d
                WHERE d.youtube_state = 'pending' AND (d.youtube_attempted_at IS NULL OR d.youtube_attempted_at < @stale)
                  AND (d.thumbnail_expires_at IS NULL OR d.thumbnail_attachment_id IS NOT NULL OR d.thumbnail_expires_at <= @now)
                ORDER BY d.youtube_attempted_at NULLS FIRST, d.id
                LIMIT 1
                FOR UPDATE SKIP LOCKED)
            RETURNING v.id, (SELECT w.project_id FROM work_item w WHERE w.id = v.work_item_id) AS ProjectId, v.work_item_id AS ItemId,
                      v.title, v.description, v.visibility, v.attachment_id AS AttachmentId, v.tags, v.category_id AS CategoryId, v.language,
                      v.playlist_id AS PlaylistId, v.thumbnail_expires_at IS NOT NULL AS ThumbnailAsked, v.thumbnail_attachment_id AS ThumbnailAttachmentId
            """,
            new { now, stale = now - Lease }, cancellationToken: cancellationToken));
    }

    // Returns whether the video was published.
    private async Task<bool> ForwardAsync(Claimed claimed, CancellationToken cancellationToken)
    {
        var channel = await YouTubeSend.ChannelAsync(dataSource, claimed.ProjectId, cancellationToken);
        if (channel is null)
        {
            await FinishAsync(claimed, "none", null, null, null, null, cancellationToken);
            return false;
        }

        if (await SizeAsync(claimed, cancellationToken) is not { } size)
        {
            await FinishAsync(claimed, "failed", VideoGone, null, null, null, cancellationToken);
            return false;
        }

        using var scope = scopes.CreateScope();
        var visibility = claimed.Visibility is null ? channel.Visibility : Enum.Parse<YouTubeVisibility>(claimed.Visibility, ignoreCase: true);
        var upload = new YouTubeUpload(
            claimed.Title, claimed.Description, visibility, "video/mp4", claimed.Tags.Length == 0 ? null : (string[])claimed.Tags, claimed.CategoryId, claimed.Language);
        try
        {
            var sent = await YouTubeSend.SendAsync(scope.ServiceProvider, time, channel, upload, claimed.AttachmentId!.Value, size, VideoGone, cancellationToken);
            var extras = await ExtrasAsync(scope.ServiceProvider, claimed, sent, cancellationToken);
            await FinishAsync(claimed, "published", null, sent.VideoId, sent.Privacy.ToString().ToLowerInvariant(), extras, cancellationToken);
            logger.LogInformation("Item video {VideoId} was forwarded to YouTube as {YouTubeVideoId}", claimed.Id, sent.VideoId);
            return true;
        }
        catch (YouTubeFailureException failure)
        {
            logger.LogWarning(failure, "Forwarding item video {VideoId} to YouTube failed ({Kind})", claimed.Id, failure.Kind);
            await FinishAsync(claimed, "failed", failure.Message, null, null, null, cancellationToken);
            return false;
        }
    }

    // The thumbnail and the playlist, after the video is up; the warning says what didn't stick, for the person to see, and is null when everything did.
    private async Task<Extras> ExtrasAsync(IServiceProvider services, Claimed claimed, YouTubeSend.Sent sent, CancellationToken cancellationToken)
    {
        var client = services.GetRequiredService<IYouTubeClient>();
        var warnings = new List<string>();
        var thumbnail = false;
        var playlist = false;
        if (claimed.ThumbnailAttachmentId is { } thumbnailId)
        {
            var refused = await ThumbnailAsync(services, client, sent, thumbnailId, cancellationToken);
            thumbnail = refused is null;
            warnings.Add(refused ?? string.Empty);
        }
        else if (claimed.ThumbnailAsked)
        {
            warnings.Add("No thumbnail arrived before its link expired, so YouTube picked a frame.");
        }

        if (claimed.PlaylistId is { } playlistId)
        {
            try
            {
                await client.AddToPlaylistAsync(sent.AccessToken, playlistId, sent.VideoId, cancellationToken);
                playlist = true;
            }
            catch (YouTubeFailureException failure)
            {
                logger.LogWarning(failure, "Adding item video {VideoId} to its playlist failed ({Kind})", claimed.Id, failure.Kind);
                warnings.Add($"The video wasn't added to playlist {playlistId}: {failure.Message} Add it in YouTube Studio.");
            }
        }

        var said = warnings.Where(w => w.Length > 0).ToList();
        return new Extras(thumbnail, playlist, said.Count == 0 ? null : string.Join(' ', said));
    }

    private async Task<string?> ThumbnailAsync(IServiceProvider services, IYouTubeClient client, YouTubeSend.Sent sent, Guid thumbnailId, CancellationToken cancellationToken)
    {
        try
        {
            var (attachment, content) = await services.GetRequiredService<IAttachmentStore>().OpenAsync(thumbnailId, cancellationToken);
            await using (content.Content)
            {
                await client.SetThumbnailAsync(sent.AccessToken, sent.VideoId, content.Content, attachment.SizeBytes, attachment.ContentType, cancellationToken);
            }

            return null;
        }
        catch (ApiException gone) when (gone.Code == ApiErrorCodes.NotFound)
        {
            return "The thumbnail is no longer on the work item, so YouTube picked a frame.";
        }
        catch (YouTubeFailureException failure)
        {
            logger.LogWarning(failure, "Setting the thumbnail of YouTube video {YouTubeVideoId} failed ({Kind})", sent.VideoId, failure.Kind);
            var hint = failure.Kind == YouTubeFailureKind.Rejected ? " A channel can use custom thumbnails once its phone number is verified on YouTube." : string.Empty;
            return $"YouTube didn't take the thumbnail, so it picked a frame: {failure.Message}{hint} Set it in YouTube Studio.";
        }
    }

    // The size of the video's live file on its own item; null when it was replaced or removed since the upload.
    private async Task<long?> SizeAsync(Claimed claimed, CancellationToken cancellationToken)
    {
        if (claimed.AttachmentId is not { } attachmentId)
        {
            return null;
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<long?>(new CommandDefinition(
            "SELECT size_bytes FROM attachment WHERE id = @attachmentId AND work_item_id = @itemId AND archived_at IS NULL",
            new { attachmentId, itemId = claimed.ItemId }, cancellationToken: cancellationToken));
    }

    // Writes the outcome, only while the video is still pending: a retry or a second runner meanwhile has set its own state.
    private async Task FinishAsync(Claimed claimed, string state, string? failure, string? videoId, string? privacy, Extras? extras, CancellationToken cancellationToken)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            var saved = await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE item_video SET youtube_state = @state, youtube_failure = @failure, youtube_warning = @warning, youtube_video_id = @videoId, youtube_privacy = @privacy,
                    youtube_attempted_at = @now
                WHERE id = @id AND youtube_state = 'pending'
                """,
                new { claimed.Id, state, failure, warning = extras?.Warning, videoId, privacy, now = time.GetUtcNow() }, cancellationToken: cancellationToken));
            if (saved == 0)
            {
                logger.LogWarning("Item video {VideoId} changed while it was being forwarded to YouTube, so the outcome ({State}) was not recorded", claimed.Id, state);
                return;
            }
        }

        if (state is "published" or "failed")
        {
            usage.Track(new UsageEvent(
                UsageEventNames.ItemVideoYouTubeSent, UsageSurface.System, UsageActor.System, claimed.ProjectId, 1, state == "published" ? UsageOutcome.Ok : UsageOutcome.Error,
                null, null, $"system:{nameof(ItemVideoYouTubePublisher)}", time.GetUtcNow(),
                extras is null ? new Dictionary<string, object>() : new Dictionary<string, object> { [UsageProps.Thumbnail] = extras.Thumbnail, [UsageProps.Playlist] = extras.Playlist }));
        }

        await events.PublishAsync(new AttachmentsChanged(claimed.ProjectId, claimed.ItemId));
    }

    // A host that is stopping gives the claim back, so the next one picks it up without waiting out the lease.
    private async Task ReleaseAsync(Claimed claimed)
    {
        using var limit = new CancellationTokenSource(ReleaseLimit, time);
        await using var connection = await dataSource.OpenConnectionAsync(limit.Token);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE item_video SET youtube_attempted_at = NULL WHERE id = @id AND youtube_state = 'pending'", new { claimed.Id }, cancellationToken: limit.Token));
    }
}
