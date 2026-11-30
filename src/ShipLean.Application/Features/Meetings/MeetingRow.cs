using System.Text.Json;
using ShipLean.Contracts;
using ShipLean.Contracts.Meetings;
using ShipLean.Core;

namespace ShipLean.Application.Features.Meetings;

// One row of the shared meeting read, with its attendees as the JSON the query built. Maps to the two DTOs.
internal sealed record MeetingRow(
    string Key,
    string Title,
    DateTimeOffset StartedAt,
    int? DurationMinutes,
    string? Source,
    string? Summary,
    string? Transcript,
    bool HasTranscript,
    int? TranscriptLineCount,
    int? TranscriptWordCount,
    string? TranscriptPreview,
    DateTimeOffset? TranscriptEditedAt,
    string? TranscriptEditedBy,
    int LinkCount,
    int AttachmentCount,
    int Revision,
    string ProjectKey,
    string Attendees)
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web);

    public MeetingDto ToDto(IViewerZone zone) => new(
        Key, Title, StartedAt, DisplayDate.DayTime(StartedAt, zone.Zone), DurationMinutes, Source, Summary, Transcript, HasTranscript,
        TranscriptEditedAt, TranscriptEditedBy, ParseAttendees(), LinkCount, AttachmentCount, Revision, $"/p/{ProjectKey}/meetings/{Key}",
        TranscriptLineCount, TranscriptWordCount, TranscriptPreview);

    private const int SummaryLineLength = 140;

    public MeetingListItemDto ToListItem(IViewerZone zone, DateTimeOffset now) => new(
        Key, Title, StartedAt, DisplayDate.DayTime(StartedAt, zone.Zone), DisplayDate.WeekLabel(StartedAt, now, zone.Zone), SummaryLine(),
        DurationMinutes, Source, ParseAttendees(), LinkCount, AttachmentCount);

    // The first non-blank line of the summary, cut to 140 characters.
    private string? SummaryLine()
    {
        var line = (Summary ?? "").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        if (line is null || line.Length <= SummaryLineLength)
        {
            return line;
        }

        return line[..(SummaryLineLength - 1)].TrimEnd() + "…";
    }

    private IReadOnlyList<MeetingAttendeeDto> ParseAttendees() => JsonSerializer.Deserialize<List<MeetingAttendeeDto>>(Attendees, Wire)!;
}
