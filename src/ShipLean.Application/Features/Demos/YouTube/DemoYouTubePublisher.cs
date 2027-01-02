using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.Demos.YouTube;

// The hosted loop that forwards kept demo videos to YouTube, every 30 seconds (K12). A pass claims one pending sprint demo or Feature demo at a time with FOR UPDATE SKIP LOCKED
// and stamps its attempt, so a second runner skips it; the lock lasts only as long as the claim, not the upload, so nothing else waits on the row. A stamp
// older than the lease means the runner that took it died, and the demo is claimed again. A pass that fails is logged rather than allowed to stop the host.
// The demo's thumbnail, when it has one, follows the video; what goes wrong with it is a warning on the published demo, never a failed send.
// This has been exercised against the fake and the stub, not against Google.
public sealed class DemoYouTubePublisher(
    NpgsqlDataSource dataSource, IServiceScopeFactory scopes, IProjectEvents events, IUsageEvents usage, TimeProvider time, ILogger<DemoYouTubePublisher> logger)
    : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan ReleaseLimit = TimeSpan.FromSeconds(10);
    private const string UnknownFailure = "ShipLean could not send the video to YouTube. Try again.";
    private const string VideoGone = "The demo video is no longer on the work item, so there is nothing to send to YouTube. Upload the demo again.";

    // Id is the sprint's, or the Feature's for a Feature demo; Name is its name or title.
    private sealed record Claimed(bool OfFeature, Guid Id, Guid ProjectId, string ProjectName, string Name, Guid? ItemId, Guid? VideoId, Guid? ChaptersId, Guid? ThumbnailId)
    {
        public string Owner => OfFeature ? "Feature" : "sprint";

        public string SentEvent => OfFeature ? UsageEventNames.FeatureDemoYouTubeSent : UsageEventNames.SprintDemoYouTubeSent;

        public ProjectEvent Changed => OfFeature ? new FeatureDemoChanged(ProjectId, Id) : new SprintDemoChanged(ProjectId, Id);
    }

    private sealed record File(Guid Id, long SizeBytes);

    // How a claim ended, for the demo's row.
    private sealed record Outcome(string State, string? Failure = null, string? VideoId = null, string? Privacy = null);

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

    // Forwards every pending demo that is due and returns how many were published. A failure of one is recorded on it and does not stop the rest.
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
                // Whatever went wrong, the demo must not be picked up again by itself: it ends failed, and a person retries it.
                logger.LogError(failed, "Forwarding the demo of {Owner} {OwnerId} to YouTube failed", claimed.Owner, claimed.Id);
                await FinishAsync(claimed, new Outcome("failed", UnknownFailure), cancellationToken);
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
            logger.LogError(failed, "Forwarding demo videos to YouTube failed");
        }
    }

    private async Task<Claimed?> ClaimAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var values = new { now, stale = now - Lease };
        return await connection.QuerySingleOrDefaultAsync<Claimed>(new CommandDefinition(ClaimSprintSql, values, cancellationToken: cancellationToken))
            ?? await connection.QuerySingleOrDefaultAsync<Claimed>(new CommandDefinition(ClaimFeatureSql, values, cancellationToken: cancellationToken));
    }

    private const string ClaimSprintSql =
            """
            UPDATE sprint s SET demo_youtube_attempted_at = @now
            WHERE s.id = (
                SELECT d.id FROM sprint d
                WHERE d.demo_youtube_state = 'pending' AND d.archived_at IS NULL AND (d.demo_youtube_attempted_at IS NULL OR d.demo_youtube_attempted_at < @stale)
                ORDER BY d.demo_youtube_attempted_at NULLS FIRST, d.id
                LIMIT 1
                FOR UPDATE SKIP LOCKED)
            RETURNING false AS OfFeature, s.id, s.project_id AS ProjectId, (SELECT p.name FROM project p WHERE p.id = s.project_id) AS ProjectName, s.name AS Name,
                      s.demo_work_item_id AS ItemId, s.demo_video_attachment_id AS VideoId, s.demo_chapters_attachment_id AS ChaptersId,
                      s.demo_thumbnail_attachment_id AS ThumbnailId
            """;

    // A removed Feature's demo waits, as an archived sprint's does.
    private const string ClaimFeatureSql =
        """
        UPDATE feature_demo f SET youtube_attempted_at = @now
        WHERE f.feature_id = (
            SELECT d.feature_id FROM feature_demo d
            JOIN work_item w ON w.id = d.feature_id JOIN state st ON st.id = w.state_id
            WHERE d.youtube_state = 'pending' AND st.category <> 'removed' AND (d.youtube_attempted_at IS NULL OR d.youtube_attempted_at < @stale)
            ORDER BY d.youtube_attempted_at NULLS FIRST, d.feature_id
            LIMIT 1
            FOR UPDATE OF d SKIP LOCKED)
        RETURNING true AS OfFeature, f.feature_id AS Id, f.project_id AS ProjectId, (SELECT p.name FROM project p WHERE p.id = f.project_id) AS ProjectName,
                  (SELECT w.title FROM work_item w WHERE w.id = f.feature_id) AS Name, f.work_item_id AS ItemId, f.video_attachment_id AS VideoId,
                  f.chapters_attachment_id AS ChaptersId, f.thumbnail_attachment_id AS ThumbnailId
        """;

    private const string FinishSprintSql =
        """
        UPDATE sprint SET demo_youtube_state = @state, demo_youtube_failure = @failure, demo_youtube_video_id = @videoId,
                          demo_youtube_privacy = @privacy, demo_youtube_warning = NULL, demo_youtube_attempted_at = @now
        WHERE id = @id AND demo_youtube_state = 'pending' AND demo_video_attachment_id IS NOT DISTINCT FROM @attachmentId
        """;

    private const string FinishFeatureSql =
        """
        UPDATE feature_demo SET youtube_state = @state, youtube_failure = @failure, youtube_video_id = @videoId,
                                youtube_privacy = @privacy, youtube_warning = NULL, youtube_attempted_at = @now
        WHERE feature_id = @id AND youtube_state = 'pending' AND video_attachment_id IS NOT DISTINCT FROM @attachmentId
        """;

    // Only while the row still holds the video the warning is about: a remake has cleared its id.
    private const string WarnSprintSql = "UPDATE sprint SET demo_youtube_warning = @warning WHERE id = @id AND demo_youtube_video_id = @videoId";
    private const string WarnFeatureSql = "UPDATE feature_demo SET youtube_warning = @warning WHERE feature_id = @id AND youtube_video_id = @videoId";

    private const string ReleaseSprintSql = "UPDATE sprint SET demo_youtube_attempted_at = NULL WHERE id = @id AND demo_youtube_state = 'pending'";
    private const string ReleaseFeatureSql = "UPDATE feature_demo SET youtube_attempted_at = NULL WHERE feature_id = @id AND youtube_state = 'pending'";

    // Returns whether the video was published.
    private async Task<bool> ForwardAsync(Claimed claimed, CancellationToken cancellationToken)
    {
        var channel = await YouTubeSend.ChannelAsync(dataSource, claimed.ProjectId, cancellationToken);
        if (channel is null)
        {
            await FinishAsync(claimed, new Outcome("none"), cancellationToken);
            return false;
        }

        using var scope = scopes.CreateScope();
        var files = await FilesAsync(claimed, cancellationToken);
        if (claimed.VideoId is not { } videoId || !files.TryGetValue(videoId, out var video))
        {
            await FinishAsync(claimed, new Outcome("failed", VideoGone), cancellationToken);
            return false;
        }

        try
        {
            var sent = await SendAsync(scope.ServiceProvider, claimed, channel, video, files, cancellationToken);
            // The video is up, so it is recorded before anything else and even by a stopping host: a demo left pending is sent a second time.
            if (await FinishAsync(claimed, new Outcome("published", null, sent.VideoId, sent.Privacy.ToString().ToLowerInvariant()), CancellationToken.None))
            {
                await ThumbnailAsync(scope.ServiceProvider, claimed, sent);
            }

            logger.LogInformation("The demo of {Owner} {OwnerId} was forwarded to YouTube as {YouTubeVideoId}", claimed.Owner, claimed.Id, sent.VideoId);
            return true;
        }
        catch (YouTubeFailureException failure)
        {
            logger.LogWarning(failure, "Forwarding the demo of {Owner} {OwnerId} to YouTube failed ({Kind})", claimed.Owner, claimed.Id, failure.Kind);
            await FinishAsync(claimed, new Outcome("failed", failure.Message), cancellationToken);
            return false;
        }
    }

    // The demo's thumbnail, when it has one, on the video just recorded, and then the send's usage event, which says whether it was set. Not cancelled by
    // a stopping host, which has nothing left to send again; the client's own limit bounds it.
    private async Task ThumbnailAsync(IServiceProvider services, Claimed claimed, YouTubeSend.Sent sent)
    {
        var warning = claimed.ThumbnailId is { } thumbnailId ? await YouTubeThumbnail.SetAsync(services, sent, thumbnailId, logger, CancellationToken.None) : null;
        if (warning is not null)
        {
            await using (var connection = await dataSource.OpenConnectionAsync(CancellationToken.None))
            {
                await connection.ExecuteAsync(claimed.OfFeature ? WarnFeatureSql : WarnSprintSql, new { claimed.Id, sent.VideoId, warning });
            }

            await events.PublishAsync(claimed.Changed);
        }

        TrackSend(claimed, UsageOutcome.Ok, new Dictionary<string, object> { [UsageProps.Thumbnail] = claimed.ThumbnailId is not null && warning is null });
    }

    private void TrackSend(Claimed claimed, UsageOutcome outcome, IReadOnlyDictionary<string, object> properties)
        => usage.Track(new UsageEvent(
            claimed.SentEvent, UsageSurface.System, UsageActor.System, claimed.ProjectId, 1, outcome, null, null, $"system:{nameof(DemoYouTubePublisher)}", time.GetUtcNow(),
            properties));

    private async Task<YouTubeSend.Sent> SendAsync(
        IServiceProvider services, Claimed claimed, YouTubeSend.Channel channel, File video, IReadOnlyDictionary<Guid, File> files, CancellationToken cancellationToken)
    {
        var description = DemoYouTubeDescription.Of(await ChaptersAsync(services.GetRequiredService<IAttachmentStore>(), claimed.ChaptersId, files, cancellationToken));
        var upload = new YouTubeUpload(DemoYouTubeDescription.Title(claimed.ProjectName, claimed.Name), description, channel.Visibility, "video/mp4");
        return await YouTubeSend.SendAsync(services, time, channel, upload, video.Id, video.SizeBytes, VideoGone, cancellationToken);
    }

    private static async Task<string?> ChaptersAsync(IAttachmentStore attachments, Guid? chaptersId, IReadOnlyDictionary<Guid, File> files, CancellationToken cancellationToken)
    {
        if (chaptersId is not { } id || !files.ContainsKey(id))
        {
            return null;
        }

        try
        {
            var (_, content) = await attachments.OpenAsync(id, cancellationToken);
            await using (content.Content)
            {
                using var reader = new StreamReader(content.Content);
                return await reader.ReadToEndAsync(cancellationToken);
            }
        }
        catch (ApiException gone) when (gone.Code == ApiErrorCodes.NotFound)
        {
            return null;
        }
    }

    // Only the live files of the demo's own item: a pointer to an archived file, or to another item's, reads as no file.
    private async Task<IReadOnlyDictionary<Guid, File>> FilesAsync(Claimed claimed, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. new[] { claimed.VideoId, claimed.ChaptersId }.OfType<Guid>()];
        if (claimed.ItemId is not { } itemId || ids.Length == 0)
        {
            return new Dictionary<Guid, File>();
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<File>(new CommandDefinition(
            "SELECT id, size_bytes AS SizeBytes FROM attachment WHERE id = ANY(@ids) AND work_item_id = @itemId AND archived_at IS NULL",
            new { ids, itemId }, cancellationToken: cancellationToken))).ToDictionary(f => f.Id);
    }

    // Writes the outcome, only while the demo still waits on the file this pass sent: a delivery that replaced it meanwhile has set its own state.
    // Returns whether it was written.
    private async Task<bool> FinishAsync(Claimed claimed, Outcome outcome, CancellationToken cancellationToken)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            var saved = await connection.ExecuteAsync(new CommandDefinition(
                claimed.OfFeature ? FinishFeatureSql : FinishSprintSql,
                new
                {
                    claimed.Id, outcome.State, outcome.Failure, outcome.VideoId, outcome.Privacy, now = time.GetUtcNow(), attachmentId = claimed.VideoId,
                },
                cancellationToken: cancellationToken));
            if (saved == 0)
            {
                logger.LogWarning("The demo of {Owner} {OwnerId} changed while it was being forwarded to YouTube, so the outcome ({State}) was not recorded", claimed.Owner, claimed.Id, outcome.State);
                return false;
            }
        }

        if (outcome.State == "failed")
        {
            TrackSend(claimed, UsageOutcome.Error, new Dictionary<string, object>());
        }

        await events.PublishAsync(claimed.Changed);
        return true;
    }

    // A host that is stopping gives the claim back, so the next one picks it up without waiting out the lease.
    private async Task ReleaseAsync(Claimed claimed)
    {
        using var limit = new CancellationTokenSource(ReleaseLimit, time);
        await using var connection = await dataSource.OpenConnectionAsync(limit.Token);
        await connection.ExecuteAsync(new CommandDefinition(
            claimed.OfFeature ? ReleaseFeatureSql : ReleaseSprintSql, new { claimed.Id }, cancellationToken: limit.Token));
    }
}
