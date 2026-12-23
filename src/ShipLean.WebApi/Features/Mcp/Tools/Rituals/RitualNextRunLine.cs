using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Rituals;

// One coming run, as a label in the user's zone and one in UTC.
internal sealed record RitualNextRunLine(
    [property: JsonPropertyName("local")] string Local,
    [property: JsonPropertyName("utc")] string Utc);
