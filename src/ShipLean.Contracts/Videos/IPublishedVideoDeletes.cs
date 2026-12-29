namespace ShipLean.Contracts.Videos;

// Taking a published video off YouTube. The caller checks access to the item first and picks the video with IPublishedVideos.
public interface IPublishedVideoDeletes
{
    // Deletes the video on YouTube, then marks its row. True when YouTube no longer had it: the row is marked all the same.
    Task<bool> DeleteAsync(PublishedVideo video, string? agentStamp, CancellationToken cancellationToken = default);
}
