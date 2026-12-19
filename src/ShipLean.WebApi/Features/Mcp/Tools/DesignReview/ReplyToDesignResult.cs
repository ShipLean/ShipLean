using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.DesignReview;

// What reply_to_design returns: how many comments got a reply and how many of those it resolved.
public sealed record ReplyToDesignResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("replied")] int Replied,
    [property: JsonPropertyName("resolved")] int Resolved) : McpResult(Project, OpenUrl);
