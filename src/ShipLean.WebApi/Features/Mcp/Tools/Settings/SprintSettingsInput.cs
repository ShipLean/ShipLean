using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The Sprints & forecast fields an agent wants changed. A field left out keeps its value.
public sealed record SprintSettingsInput
{
    [JsonPropertyName("velocity_window"), Description("How many finished sprints the velocity is averaged over.")]
    public int? VelocityWindow { get; init; }

    [JsonPropertyName("velocity_override"), Description("A velocity in points to use in place of the measured one, or \"none\" to use the measured one.")]
    public JsonElement? VelocityOverride { get; init; }

    [JsonPropertyName("sprint_naming"), Description("How new sprints are named: number (Sprint 12) or year_quarter_number (2026 Q4 Sprint 3).")]
    public string? SprintNaming { get; init; }

    [JsonPropertyName("estimate_unit"), Description("What the project estimates in: points or tokens. Switching to tokens turns ctx: tags into estimates.")]
    public string? EstimateUnit { get; init; }
}
