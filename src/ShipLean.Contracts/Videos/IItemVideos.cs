namespace ShipLean.Contracts.Videos;

// Videos published from a work item to the project's YouTube channel (publish_video). The caller checks access to the item or attachment first.
public interface IItemVideos
{
    // Writes the video's row and a one-use upload link for its MP4. The link lives 24 hours.
    Task<ItemVideoUploadLink> CreateAsync(NewItemVideo video, CancellationToken cancellationToken = default);

    // Puts a failed send back in the queue; the attachment's bytes are sent again. Conflict when its send hasn't failed, NotFound when it isn't a published video.
    Task RetryYouTubeAsync(Guid attachmentId, CancellationToken cancellationToken = default);
}
