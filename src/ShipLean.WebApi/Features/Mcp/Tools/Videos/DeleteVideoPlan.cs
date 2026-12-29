namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// What delete_video's preview seals: the item and the one video it showed, by its row and its YouTube id.
internal sealed record DeleteVideoPlan(Guid ItemId, Guid RowId, string YouTubeVideoId);
