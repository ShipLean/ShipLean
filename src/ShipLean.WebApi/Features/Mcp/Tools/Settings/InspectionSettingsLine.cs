using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The Inspection tab.
internal sealed record InspectionSettingsLine(
    [property: JsonPropertyName("enabled")] bool Enabled,
    [property: JsonPropertyName("show_content")] bool ShowContent,
    [property: JsonPropertyName("tenant_override")] string? TenantOverride,
    [property: JsonPropertyName("selector_override")] string? SelectorOverride,
    [property: JsonPropertyName("store")] string Store);
