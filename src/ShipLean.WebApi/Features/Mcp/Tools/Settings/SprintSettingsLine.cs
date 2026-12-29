using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The Sprints & forecast tab. VelocityOverride null means the measured velocity is used.
internal sealed record SprintSettingsLine(
    [property: JsonPropertyName("velocity_window")] int VelocityWindow,
    [property: JsonPropertyName("velocity_override")] decimal? VelocityOverride,
    [property: JsonPropertyName("sprint_naming")] string SprintNaming,
    [property: JsonPropertyName("estimate_unit")] string EstimateUnit);
