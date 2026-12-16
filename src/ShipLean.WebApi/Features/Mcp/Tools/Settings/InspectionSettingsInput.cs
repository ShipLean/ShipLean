using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The Inspection fields an agent wants changed. A field left out keeps its value; an empty text clears an override.
public sealed record InspectionSettingsInput
{
    [JsonPropertyName("enabled"), Description("Whether agent runs show on the project.")]
    public bool? Enabled { get; init; }

    [JsonPropertyName("show_content"), Description("Whether prompts and tool content show in a run.")]
    public bool? ShowContent { get; init; }

    [JsonPropertyName("tenant_override"), Description("The telemetry store's tenant for this project. Empty for the instance's.")]
    public string? TenantOverride { get; init; }

    [JsonPropertyName("selector_override"), Description("The log stream selector for this project, in braces. Empty for the instance's.")]
    public string? SelectorOverride { get; init; }
}
