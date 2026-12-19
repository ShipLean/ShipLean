using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// label: proposed, in progress, shipped or dropped, as Design › Mock-ups shows it.
public sealed record DesignMockupsFeatureLine(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("screens")] int Screens,
    [property: JsonPropertyName("pages")] int Pages,
    [property: JsonPropertyName("last_added")] string LastAdded,
    [property: JsonPropertyName("designs"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Designs = null);
