namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// What publish_video's preview seals: the item, the text and visibility as checked, and the channel they were shown against.
internal sealed record PublishVideoPlan(Guid ItemId, string Title, string Description, string Visibility, string? Channel);
