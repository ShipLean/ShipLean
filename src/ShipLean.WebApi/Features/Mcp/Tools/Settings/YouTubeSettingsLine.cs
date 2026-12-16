using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The project's YouTube connection: off (not set up on this instance), not_connected, pending (a check has to pass) or connected. Refusal is why the last check failed.
internal sealed record YouTubeSettingsLine(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("channel")] string? Channel,
    [property: JsonPropertyName("visibility")] string? Visibility,
    [property: JsonPropertyName("checked")] string? Checked,
    [property: JsonPropertyName("refusal")] string? Refusal);
