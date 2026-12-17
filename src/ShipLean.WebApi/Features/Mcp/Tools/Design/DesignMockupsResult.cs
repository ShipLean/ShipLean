using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// Exactly one of features (the list), feature (one Feature's files) or unmarked is set; the other two are left out.
public sealed record DesignMockupsResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("features")] IReadOnlyList<DesignMockupsFeatureLine>? Features = null,
    [property: JsonPropertyName("feature")] DesignMockupsFeatureFiles? Feature = null,
    [property: JsonPropertyName("unmarked")] IReadOnlyList<DesignUnmarkedLine>? Unmarked = null) : McpResult(Project, OpenUrl);
