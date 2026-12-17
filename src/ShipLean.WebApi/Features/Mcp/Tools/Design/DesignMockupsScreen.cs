using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Design;

// One screen: the light picture and, when there is one, its dark partner.
public sealed record DesignMockupsScreen(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("light")] DesignMockupsFile Light,
    [property: JsonPropertyName("dark")] DesignMockupsFile? Dark);
