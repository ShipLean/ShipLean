using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// The GitHub issue intake fields an agent wants changed. A field left out keeps its value.
public sealed record IssueIntakeSettingsInput
{
    [JsonPropertyName("enabled"), Description("Whether issues from the project's GitHub repository come into ShipLean.")]
    public bool? Enabled { get; init; }

    [JsonPropertyName("run_as"), Description("The project member proposals run as: a name, an email or me. Empty for nobody, while intake is off.")]
    public string? RunAs { get; init; }

    [JsonPropertyName("max_rounds"), Description("How many rounds of questions one issue may take.")]
    public int? MaxRounds { get; init; }
}
