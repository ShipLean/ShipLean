using System.Text.Json.Serialization;

namespace ShipLean.WebApi.Features.Mcp.Tools.Retros.Analysis;

// An action item the run makes: what decide_retro_actions shows, plus the text it gets. The last three are null for an action with no text of its own.
internal sealed record RecordRetroAnalysisCreateLine(
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("fix_type")] string FixType,
    [property: JsonPropertyName("theme")] string? Theme,
    [property: JsonPropertyName("covers")] int Covers,
    [property: JsonPropertyName("possible_duplicates")] IReadOnlyList<DecideDuplicateLine> PossibleDuplicates,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("acceptance_criteria")] IReadOnlyList<string>? AcceptanceCriteria,
    [property: JsonPropertyName("question")] RecordRetroAnalysisQuestion? Question);
