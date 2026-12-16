using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// One setting a change touches, as the preview shows it: the field, its value now and its value after.
public sealed record SettingChangeLine(
    [property: JsonPropertyName("field")] string Field,
    [property: JsonPropertyName("from")] string From,
    [property: JsonPropertyName("to")] string To);
