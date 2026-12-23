using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Retros.Analysis;

public sealed record RetroAnalysisOptionInput
{
    [JsonPropertyName("name"), Description("A short name, at most 120 characters.")]
    public string? Name { get; init; }

    [JsonPropertyName("description"), Description("What taking this option means.")]
    public string? Description { get; init; }

    [JsonPropertyName("recommended"), Description("True for exactly one option.")]
    public bool Recommended { get; init; }
}
