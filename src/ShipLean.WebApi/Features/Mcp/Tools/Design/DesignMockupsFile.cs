using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// download_url is a short-lived Download link, reusable until expires_at: curl -o <file> '<url>'.
public sealed record DesignMockupsFile(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("download_url")] string DownloadUrl,
    [property: JsonPropertyName("expires_at")] DateTimeOffset ExpiresAt);
