using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The demo brand fields an agent wants changed.
public sealed record DemoBrandSettingsInput
{
    [JsonPropertyName("tokens"), Description("The whole design token text, one --name: value; line each; replaces the old one. Empty for the defaults.")]
    public string? Tokens { get; init; }
}
