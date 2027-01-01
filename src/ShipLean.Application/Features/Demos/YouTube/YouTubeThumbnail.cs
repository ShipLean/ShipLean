using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.YouTube;

// The custom thumbnail of a video YouTubeSend just sent, for both publishers (demos and item videos). The video is up by then, so nothing that goes
// wrong here fails the send: it comes back as a warning for the person to see, and null means the thumbnail was set.
internal static class YouTubeThumbnail
{
    public static async Task<string?> SetAsync(IServiceProvider services, YouTubeSend.Sent sent, Guid thumbnailId, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            var (attachment, content) = await services.GetRequiredService<IAttachmentStore>().OpenAsync(thumbnailId, cancellationToken);
            await using (content.Content)
            {
                await services.GetRequiredService<IYouTubeClient>().SetThumbnailAsync(
                    sent.AccessToken, sent.VideoId, content.Content, attachment.SizeBytes, attachment.ContentType, cancellationToken);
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
        catch (Exception failed) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(failed, "Setting the thumbnail of YouTube video {YouTubeVideoId} failed", sent.VideoId);
            return "ShipLean could not send the thumbnail, so YouTube picked a frame. Set it in YouTube Studio.";
        }
    }
}
