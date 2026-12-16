namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// What publish_video's preview seals: the item, the text, visibility and extras as checked, and the channel they were shown against. Tags are joined with
// newlines (a tag never holds one), so the plan compares by value.
internal sealed record PublishVideoPlan(
    Guid ItemId, string Title, string Description, string Visibility, string? Channel, string Tags, string? Category, string? Language, string? PlaylistId, bool Thumbnail);
