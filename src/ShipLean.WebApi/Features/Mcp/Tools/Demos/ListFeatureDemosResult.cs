using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Demos;

// list_feature_demos: total counts every match, not only the Features returned.
public sealed record ListFeatureDemosResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("total")] int Total,
    [property: JsonPropertyName("features")] IReadOnlyList<FeatureDemoLine> Features) : McpResult(Project, OpenUrl);
