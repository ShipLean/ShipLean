using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// applied false: a preview, nothing uploaded. applied true: the check ran; Passed says whether the channel is connected at the visibility, and Refusal why not
// (with Passed it can still name a test video that has to be deleted by hand).
internal sealed record CheckYouTubeChannelResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("applied")] bool Applied,
    [property: JsonPropertyName("channel")] string? Channel,
    [property: JsonPropertyName("visibility")] string Visibility,
    [property: JsonPropertyName("passed")] bool? Passed,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("checked")] string? Checked,
    [property: JsonPropertyName("refusal")] string? Refusal,
    [property: JsonPropertyName("plan")] string? Plan,
    [property: JsonPropertyName("expires_in_minutes")] int? ExpiresInMinutes) : McpResult(Project, OpenUrl);
