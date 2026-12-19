using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// download_url is a short-lived Download link, reusable until expires_at: curl -o <file> '<url>'. design and open_comments are set on pages only, and only while design review is on (left out when it is off): whether the page is a design to review (design review on) and its open design comments.
public sealed record DesignMockupsFile(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("download_url")] string DownloadUrl,
    [property: JsonPropertyName("expires_at")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("design"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Design = null,
    [property: JsonPropertyName("open_comments"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? OpenComments = null);
