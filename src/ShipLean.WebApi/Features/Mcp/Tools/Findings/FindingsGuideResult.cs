using System.Text.Json.Serialization;
using ShipLean.Contracts.Findings.Names;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Findings;

// One part of the guide as Markdown (Part is null for the list of parts), and the names already in use.
public sealed record FindingsGuideResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("part")] string? Part,
    [property: JsonPropertyName("markdown")] string Markdown,
    [property: JsonPropertyName("names")] IReadOnlyList<FindingsNameDto> Names) : McpResult(Project, OpenUrl);
