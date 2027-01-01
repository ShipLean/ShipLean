using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Integrations;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.YouTube;

// The send both publishers share (sprint demos and item videos): read the project's connected channel, upload one kept attachment to it, read the
// privacy back, and take the video down again when the read-back fails. This has been exercised against the fake and the stub, not against Google.
internal static class YouTubeSend
{
    private static readonly TimeSpan TakeDownLimit = TimeSpan.FromSeconds(10);

    internal sealed record Channel(string RefreshToken, YouTubeVisibility Visibility);

    // AccessToken is the one the upload used, for calls about the same video right after (its thumbnail, a playlist). Never log it.
    internal sealed record Sent(string VideoId, YouTubeVisibility Privacy, string AccessToken);

    private sealed record ChannelRow(string RefreshToken, string Visibility);

    // Only a connected channel with a visibility can be sent to; the channel is read again per send, so a disconnect since the delivery is seen.
    public static async Task<Channel?> ChannelAsync(NpgsqlDataSource dataSource, Guid projectId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<ChannelRow>(new CommandDefinition(
            """
            SELECT refresh_token AS RefreshToken, visibility FROM project_youtube_channel
            WHERE project_id = @projectId AND archived_at IS NULL AND status = 'connected' AND visibility IS NOT NULL AND refresh_token <> ''
            """,
            new { projectId }, cancellationToken: cancellationToken));
        return row is null ? null : new Channel(row.RefreshToken, Enum.Parse<YouTubeVisibility>(row.Visibility, ignoreCase: true));
    }

    // goneMessage is the failure when the attachment is no longer there to read.
    public static async Task<Sent> SendAsync(
        IServiceProvider services, TimeProvider time, Channel channel, YouTubeUpload upload, Guid attachmentId, long sizeBytes, string goneMessage, CancellationToken cancellationToken)
    {
        var settings = await services.GetRequiredService<IYouTubeSettings>().GetAsync(cancellationToken)
            ?? throw new YouTubeFailureException(YouTubeFailureKind.Rejected, "YouTube is not set up on this instance.");
        var attachments = services.GetRequiredService<IAttachmentStore>();
        var client = services.GetRequiredService<IYouTubeClient>();
        var accessToken = await client.AccessTokenAsync(settings, services.GetRequiredService<IntegrationTokens>().Unprotect(channel.RefreshToken), cancellationToken);

        string videoId;
        try
        {
            var (_, content) = await attachments.OpenAsync(attachmentId, cancellationToken);
            await using (content.Content)
            {
                videoId = await client.UploadAsync(accessToken, upload, content.Content, sizeBytes, cancellationToken);
            }
        }
        catch (ApiException gone) when (gone.Code == ApiErrorCodes.NotFound)
        {
            throw new YouTubeFailureException(YouTubeFailureKind.Rejected, goneMessage);
        }

        // The video is up: a stopping host still finishes the check, or the next run would send the video again. The client has its own limit.
        try
        {
            return new Sent(videoId, await client.ReadPrivacyAsync(accessToken, videoId, CancellationToken.None), accessToken);
        }
        catch (YouTubeFailureException readBack)
        {
            // Uploaded but unread: what YouTube made of it is unknown, so the video is taken down and a retry starts clean.
            throw new YouTubeFailureException(readBack.Kind, $"{readBack.Message} {await TakeDownAsync(client, time, accessToken, videoId)}");
        }
    }

    // Runs on its own limit so a stopping host still removes the video. Says what to tell the person.
    private static async Task<string> TakeDownAsync(IYouTubeClient client, TimeProvider time, string accessToken, string videoId)
    {
        using var limit = new CancellationTokenSource(TakeDownLimit, time);
        try
        {
            await client.DeleteAsync(accessToken, videoId, limit.Token);
            return "The video was uploaded but could not be checked, so it was removed from the channel; retry to send it again.";
        }
        catch (Exception failed) when (failed is YouTubeFailureException or OperationCanceledException)
        {
            return $"The video {videoId} was uploaded but could not be checked, and it could not be removed from the channel. Delete it in YouTube Studio before retrying.";
        }
    }
}
