using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;
using ShipLean.WebApi.Features.Mcp.Tools.Orient;

namespace ShipLean.WebApi.Features.Mcp.Tools.Planning;

// Kind is task, story or feature. A task's markdown is the brief its agent works from, a story's the lead's brief, a
// feature's the conductor view (its waves, each a table of stories). Waves and StartableWave are set for a feature only.
// meetings are those linked to the item and, for a task, its story and feature, each once (summary cut to about 600 characters);
// left out of the JSON when the project has Meetings off. commits and open_code_comments are a task's; both are empty for a story or feature.
public sealed record BriefResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("item")] string Item,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("markdown")] string Markdown,
    [property: JsonPropertyName("waves")] IReadOnlyList<BriefWave>? Waves,
    [property: JsonPropertyName("startable_wave")] string? StartableWave,
    [property: JsonPropertyName("commits")] IReadOnlyList<ItemCommit> Commits,
    [property: JsonPropertyName("open_code_comments")] IReadOnlyList<OpenCodeComment> OpenCodeComments,
    [property: JsonPropertyName("meetings"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<MeetingLine>? Meetings = null) : McpResult(Project, OpenUrl);
