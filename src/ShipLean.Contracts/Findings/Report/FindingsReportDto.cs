using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.Contracts.Findings.Report;

// The findings_report result. Together is null without names; ByTag is null without a tag to split by.
// The tool fills project and open_url; what the reader puts there is ignored.
public sealed record FindingsReportDto(
    string Project,
    [property: JsonPropertyName("app")] string App,
    [property: JsonPropertyName("days")] int Days,
    [property: JsonPropertyName("installation")] string? Installation,
    [property: JsonPropertyName("active_people")] int? ActivePeople,
    [property: JsonPropertyName("names")] IReadOnlyList<FindingsReportNameDto> Names,
    [property: JsonPropertyName("together")] FindingsTogetherDto? Together,
    [property: JsonPropertyName("by_tag")] IReadOnlyList<FindingsTagValueDto>? ByTag,
    string OpenUrl) : McpResult(Project, OpenUrl);
