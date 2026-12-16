using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Videos;

// applied false: a preview, nothing written; Plan and ExpiresInMinutes are set. applied true: the row and the link exist; the upload fields are set, and
// nothing goes to YouTube until the agent runs Command. Visibility is the one asked for, or the channel's when none was. The thumbnail fields are set only when
// a thumbnail was asked for and applied: the video then waits for ThumbnailCommand (or for its link to expire) before it goes to YouTube.
internal sealed record PublishVideoResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("applied")] bool Applied,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("channel")] string? Channel,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("visibility")] string Visibility,
    [property: JsonPropertyName("file_name")] string FileName,
    [property: JsonPropertyName("plan")] string? Plan,
    [property: JsonPropertyName("expires_in_minutes")] int? ExpiresInMinutes,
    [property: JsonPropertyName("upload_url")] string? UploadUrl,
    [property: JsonPropertyName("upload_expires_at")] DateTimeOffset? UploadExpiresAt,
    [property: JsonPropertyName("max_video_bytes")] long? MaxVideoBytes,
    [property: JsonPropertyName("command")] string? Command,
    [property: JsonPropertyName("thumbnail_upload_url")] string? ThumbnailUploadUrl = null,
    [property: JsonPropertyName("max_thumbnail_bytes")] long? MaxThumbnailBytes = null,
    [property: JsonPropertyName("thumbnail_command")] string? ThumbnailCommand = null) : McpResult(Project, OpenUrl);
