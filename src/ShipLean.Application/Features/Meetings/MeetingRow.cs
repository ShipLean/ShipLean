using System.Globalization;
using System.Text.Json;
using ShipLean.Contracts;
using ShipLean.Contracts.Meetings;
using ShipLean.Core;

namespace ShipLean.Application.Features.Meetings;

// One row of the shared meeting read, with its attendees as the JSON the query built. Maps to the two DTOs. The Added fields are read
// for a single meeting only (ToDto); a list row has them null.
// Source is as stored ('plaud', 'scribeworks', 'other').
internal sealed record MeetingRow(
    string Key,
    string Title,
    DateTimeOffset StartedAt,
    int? DurationMinutes,
    string? Source,
    string? ExternalId,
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
    string Attendees,
    DateTimeOffset? AddedAt,
    string? AddedByName,
    string? AddedByAgent)
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web);

    // An agent adds a meeting over MCP through add_meeting; a person adds it over the API, which has no tool name to show.
    private const string AddMeetingTool = "add_meeting";

    // scribeWorksUrl is the ScribeWorks server a scribeworks meeting links to (SHIPLEAN_SCRIBEWORKS_URL), or null when none is set.
    public MeetingDto ToDto(IViewerZone zone, Uri? scribeWorksUrl) => new(
        Key, Title, StartedAt, DisplayDate.DayTime(StartedAt, zone.Zone), DisplayDate.DayYear(StartedAt, zone.Zone), TimeRangeLabel(zone),
        DisplayDate.DayOf(StartedAt, zone.Zone).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), DisplayDate.Time(StartedAt, zone.Zone), DurationMinutes, MeetingSources.FromStored(Source), ExternalId,
        MeetingSources.ExternalUrl(MeetingSources.FromStored(Source), ExternalId, scribeWorksUrl), Summary, Transcript, HasTranscript, TranscriptEditedAt, TranscriptEditedAt is { } edited ? DisplayDate.DayTime(edited, zone.Zone) : null, TranscriptEditedBy,
        AddedByName, AddedByAgent is null ? null : AddMeetingTool, DisplayDate.DayTime(AddedAt!.Value, zone.Zone),
        ParseAttendees(), LinkCount, AttachmentCount, Revision, $"/p/{ProjectKey}/meetings/{Key}",
        TranscriptLineCount, TranscriptWordCount, TranscriptPreview);

    // "14:10–14:55": the end is the start plus the duration; just the start when the duration is unknown.
    private string TimeRangeLabel(IViewerZone zone) => DurationMinutes is { } minutes
        ? $"{DisplayDate.Time(StartedAt, zone.Zone)}–{DisplayDate.Time(StartedAt.AddMinutes(minutes), zone.Zone)}"
        : DisplayDate.Time(StartedAt, zone.Zone);

    private const int SummaryLineLength = 140;

    public MeetingListItemDto ToListItem(IViewerZone zone, DateTimeOffset now) => new(
        Key, Title, StartedAt, DisplayDate.DayTime(StartedAt, zone.Zone), DisplayDate.WeekLabel(StartedAt, now, zone.Zone), SummaryLine(),
        DurationMinutes, MeetingSources.FromStored(Source), ExternalId, ParseAttendees(), LinkCount, AttachmentCount);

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
