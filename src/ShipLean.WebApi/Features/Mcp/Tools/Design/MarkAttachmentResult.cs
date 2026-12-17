using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// One line per name: status is "marked", "unmarked", or the refusal ("not_found" or the validation message).
public sealed record MarkAttachmentResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("results")] IReadOnlyList<MarkAttachmentLine> Results) : McpResult(Project, OpenUrl);
