using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

public sealed record DesignMockupsFeatureFiles(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("last_added")] string? LastAdded,
    [property: JsonPropertyName("pages")] IReadOnlyList<DesignMockupsFile> Pages,
    [property: JsonPropertyName("screens")] IReadOnlyList<DesignMockupsScreen> Screens);
