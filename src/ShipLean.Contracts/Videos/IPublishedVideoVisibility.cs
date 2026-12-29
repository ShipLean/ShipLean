using ShipLean.Contracts.Demos;

namespace ShipLean.Contracts.Videos;

// Who can watch a video ShipLean published. The caller checks access to the item first and picks the video with IPublishedVideos.
public interface IPublishedVideoVisibility
{
    // Changes who can watch the video and records what YouTube says afterwards, which can differ from what was asked. Returns it.
    Task<YouTubeVisibility> SetAsync(PublishedVideo video, YouTubeVisibility visibility, CancellationToken cancellationToken = default);
}
