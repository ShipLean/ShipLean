using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The Demos fields an agent wants changed. A field left out keeps its value.
public sealed record DemoSettingsInput
{
    [JsonPropertyName("automatic"), Description("Whether a demo is made when a sprint closes. With sprints off a change is refused with sprints_disabled.")]
    public bool? Automatic { get; init; }

    [JsonPropertyName("environment"), Description("How an agent starts a local seeded copy of the project, at most 4,000 characters. Never put a password in it: every member can read it.")]
    public string? Environment { get; init; }
}
