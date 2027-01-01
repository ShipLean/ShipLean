using ShipLean.Contracts.Demos;

namespace ShipLean.Contracts.Videos;

// A video ShipLean put on YouTube from this work item and has not deleted. RowId is the item_video, sprint or feature_demo row (a Feature demo's is its
// Feature's id), or the replaced demo video's own row. FeatureId is set for a Feature's demo, SprintId for a sprint's.
// FileKept: its MP4 is still attached to the item, so it could be published again. ChannelTitle is the channel it was published to, null when that isn't known.
// OnConnectedChannel: that channel is the one the project is connected to now.
public sealed record PublishedVideo(
    Guid RowId, PublishedVideoSource Source, Guid ProjectId, Guid ItemId, Guid? SprintId, string Title, string FileName,
    string YouTubeVideoId, YouTubeVisibility Privacy, DateTimeOffset PublishedAt, bool FileKept, string? ChannelTitle, bool OnConnectedChannel,
    Guid? FeatureId = null)
{
    public string Url => $"https://www.youtube.com/watch?v={Uri.EscapeDataString(YouTubeVideoId)}";
}
