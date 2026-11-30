using System.Text.Json.Serialization;
using ShipLean.Contracts.Meetings;

namespace ShipLean.WebApi.Features.Mcp.Tools.Orient;

// A meeting linked to an item, as get_work_item and get_brief list it: title, date and summary, never the transcript.
// A summary longer than summaryLimit is cut and ends with an ellipsis.
public sealed record MeetingLine(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("started_at")] string StartedAt,
    [property: JsonPropertyName("started_at_label")] string StartedAtLabel,
    [property: JsonPropertyName("summary")] string? Summary)
{
    public static MeetingLine From(LinkedMeetingDto meeting, int? summaryLimit = null)
        => new(
            meeting.Key,
            meeting.Title,
            meeting.StartedAt.ToString("O"),
            meeting.StartedAtLabel,
            summaryLimit is { } limit && meeting.Summary is { } summary && summary.Length > limit ? summary[..limit].TrimEnd() + "…" : meeting.Summary);
}
