using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Backlog;

// Items are the top of the level's stack in stack order, each with its flags; Examined counts those, and so do the counts. In a
// token project the open Tasks over 100k under them follow, biggest first and capped, while counts.over_100k counts them all.
internal sealed record ReviewBacklogResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("stale_days")] int StaleDays,
    [property: JsonPropertyName("examined")] int Examined,
    [property: JsonPropertyName("counts")] FlagCounts Counts,
    [property: JsonPropertyName("items")] IReadOnlyList<ReviewedItem> Items) : McpResult(Project, OpenUrl);
