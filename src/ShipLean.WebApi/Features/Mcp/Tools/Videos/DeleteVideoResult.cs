using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// applied false: a preview, nothing deleted; Plan and ExpiresInMinutes are set. applied true: the video is off YouTube and WasAlreadyGone says whether
// YouTube no longer had it (or another call deleted it first). Visibility is who could watch it before.
internal sealed record DeleteVideoResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("applied")] bool Applied,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("youtube_url")] string YouTubeUrl,
    [property: JsonPropertyName("file_name")] string FileName,
    [property: JsonPropertyName("file_kept")] bool FileKept,
    [property: JsonPropertyName("visibility")] string Visibility,
    [property: JsonPropertyName("published_at")] DateTimeOffset PublishedAt,
    [property: JsonPropertyName("was_already_gone")] bool? WasAlreadyGone,
    [property: JsonPropertyName("plan")] string? Plan,
    [property: JsonPropertyName("expires_in_minutes")] int? ExpiresInMinutes) : McpResult(Project, OpenUrl);
