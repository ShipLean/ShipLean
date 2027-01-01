using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;
using ShipLean.WebApi.Features.Mcp.Tools.Sprint;

namespace ShipLean.WebApi.Features.Mcp.Tools.Demos;

// create_feature_demo: the upload link, the curl that uses it and the brand. The instructions are the result's Markdown, and are not repeated here.
public sealed record CreateFeatureDemoResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("feature")] string Feature,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("upload_url")] string UploadUrl,
    [property: JsonPropertyName("upload_expires_at")] DateTimeOffset UploadExpiresAt,
    [property: JsonPropertyName("max_video_bytes")] long MaxVideoBytes,
    [property: JsonPropertyName("command")] string Command,
    [property: JsonPropertyName("brand")] CreateSprintDemoBrand Brand) : McpResult(Project, OpenUrl);
