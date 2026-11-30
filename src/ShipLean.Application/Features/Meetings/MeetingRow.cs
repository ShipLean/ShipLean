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
        TranscriptEditedAt, TranscriptEditedBy, ParseAttendees(), LinkCount, AttachmentCount, Revision, $"/p/{ProjectKey}/meetings/{Key}");

    public MeetingListItemDto ToListItem(IViewerZone zone)
        => new(Key, Title, StartedAt, DisplayDate.DayTime(StartedAt, zone.Zone), ParseAttendees(), LinkCount, AttachmentCount);

    private IReadOnlyList<MeetingAttendeeDto> ParseAttendees() => JsonSerializer.Deserialize<List<MeetingAttendeeDto>>(Attendees, Wire)!;
}
