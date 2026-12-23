using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Retros.Analysis;

internal sealed record RecordRetroAnalysisAddLine(
    [property: JsonPropertyName("existing")] string Existing,
    [property: JsonPropertyName("covers")] int Covers,
    [property: JsonPropertyName("comment")] string? Comment);
