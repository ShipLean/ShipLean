namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// What check_youtube_channel's preview seals: the channel and its state as the person saw them, and the visibility to check.
internal sealed record CheckYouTubePlan(string? Channel, string Status, string Visibility);
