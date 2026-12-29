namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// What set_video_visibility's preview seals: the item, the video's row and YouTube id, and the visibility asked for.
internal sealed record SetVideoVisibilityPlan(Guid ItemId, Guid RowId, string YouTubeVideoId, string Visibility);
