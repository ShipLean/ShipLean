using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// applied false: a preview, nothing changed; Visibility is the one asked for, and Plan and ExpiresInMinutes are set. applied true: Visibility is the one
// YouTube gave, which can differ from the one asked for. VisibilityBefore is what ShipLean had on record.
internal sealed record SetVideoVisibilityResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("applied")] bool Applied,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("youtube_url")] string YouTubeUrl,
    [property: JsonPropertyName("file_name")] string FileName,
    [property: JsonPropertyName("visibility_before")] string VisibilityBefore,
    [property: JsonPropertyName("visibility")] string Visibility,
    [property: JsonPropertyName("plan")] string? Plan,
    [property: JsonPropertyName("expires_in_minutes")] int? ExpiresInMinutes) : McpResult(Project, OpenUrl);
