using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Retros.Analysis;

public sealed record RetroAnalysisExampleInput
{
    [JsonPropertyName("point"), Description("One of the pattern's point_ids.")]
    public Guid Point { get; init; }

    [JsonPropertyName("text"), Description("What that point showed.")]
    public string? Text { get; init; }
}
