namespace ShipLean.Contracts.Videos;

// The videos ShipLean has on YouTube from a work item. The caller checks access to the item first.
public interface IPublishedVideos
{
    // State published only, newest first. Reads rows by work item, so a video whose attachment was replaced or removed is still listed.
    Task<IReadOnlyList<PublishedVideo>> ListAsync(Guid itemId, CancellationToken cancellationToken = default);

    // The one video `video` names, or the item's only one when it is null or blank. `video` is a YouTube link or id, or a file name (ignoring case).
    Task<PublishedVideo> PickAsync(Guid itemId, string? video, CancellationToken cancellationToken = default);
}
