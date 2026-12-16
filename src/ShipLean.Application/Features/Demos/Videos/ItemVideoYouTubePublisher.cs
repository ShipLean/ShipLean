using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.Demos.YouTube;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Demos.Videos;

// The hosted loop that forwards videos published from work items (publish_video) to YouTube, every 30 seconds, as DemoYouTubePublisher does for sprint
// demos: a pass claims one pending video at a time with FOR UPDATE SKIP LOCKED and stamps its attempt; a stamp older than the lease means the runner that
// took it died. The send itself is YouTubeSend's. This has been exercised against the fake and the stub, not against Google.
public sealed class ItemVideoYouTubePublisher(
    NpgsqlDataSource dataSource, IServiceScopeFactory scopes, IProjectEvents events, IUsageEvents usage, TimeProvider time, ILogger<ItemVideoYouTubePublisher> logger)
    : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan ReleaseLimit = TimeSpan.FromSeconds(10);
    private const string UnknownFailure = "ShipLean could not send the video to YouTube. Try again.";
    private const string VideoGone = "The video is no longer on the work item, so there is nothing to send to YouTube. Publish it again.";

    private sealed record Claimed(Guid Id, Guid ProjectId, Guid ItemId, string Title, string Description, string? Visibility, Guid? AttachmentId);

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
                await FinishAsync(claimed, "failed", UnknownFailure, null, null, cancellationToken);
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
                ORDER BY d.youtube_attempted_at NULLS FIRST, d.id
                LIMIT 1
                FOR UPDATE SKIP LOCKED)
            RETURNING v.id, (SELECT w.project_id FROM work_item w WHERE w.id = v.work_item_id) AS ProjectId, v.work_item_id AS ItemId,
                      v.title, v.description, v.visibility, v.attachment_id AS AttachmentId
            """,
            new { now, stale = now - Lease }, cancellationToken: cancellationToken));
    }

    // Returns whether the video was published.
    private async Task<bool> ForwardAsync(Claimed claimed, CancellationToken cancellationToken)
    {
        var channel = await YouTubeSend.ChannelAsync(dataSource, claimed.ProjectId, cancellationToken);
        if (channel is null)
        {
            await FinishAsync(claimed, "none", null, null, null, cancellationToken);
            return false;
        }

        if (await SizeAsync(claimed, cancellationToken) is not { } size)
        {
            await FinishAsync(claimed, "failed", VideoGone, null, null, cancellationToken);
            return false;
        }

        using var scope = scopes.CreateScope();
        var visibility = claimed.Visibility is null ? channel.Visibility : Enum.Parse<YouTubeVisibility>(claimed.Visibility, ignoreCase: true);
        var upload = new YouTubeUpload(claimed.Title, claimed.Description, visibility, "video/mp4");
        try
        {
            var sent = await YouTubeSend.SendAsync(scope.ServiceProvider, time, channel, upload, claimed.AttachmentId!.Value, size, VideoGone, cancellationToken);
            await FinishAsync(claimed, "published", null, sent.VideoId, sent.Privacy.ToString().ToLowerInvariant(), cancellationToken);
            logger.LogInformation("Item video {VideoId} was forwarded to YouTube as {YouTubeVideoId}", claimed.Id, sent.VideoId);
            return true;
        }
        catch (YouTubeFailureException failure)
        {
            logger.LogWarning(failure, "Forwarding item video {VideoId} to YouTube failed ({Kind})", claimed.Id, failure.Kind);
            await FinishAsync(claimed, "failed", failure.Message, null, null, cancellationToken);
            return false;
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
    private async Task FinishAsync(Claimed claimed, string state, string? failure, string? videoId, string? privacy, CancellationToken cancellationToken)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            var saved = await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE item_video SET youtube_state = @state, youtube_failure = @failure, youtube_video_id = @videoId, youtube_privacy = @privacy, youtube_attempted_at = @now
                WHERE id = @id AND youtube_state = 'pending'
                """,
                new { claimed.Id, state, failure, videoId, privacy, now = time.GetUtcNow() }, cancellationToken: cancellationToken));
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
                null, null, $"system:{nameof(ItemVideoYouTubePublisher)}", time.GetUtcNow(), new Dictionary<string, object>()));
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
