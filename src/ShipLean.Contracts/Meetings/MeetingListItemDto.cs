namespace ShipLean.Contracts.Meetings;

// A row of the Meetings page.
public sealed record MeetingListItemDto(
    string Key,
    string Title,
    DateTimeOffset StartedAt,
    string StartedAtLabel,
    IReadOnlyList<MeetingAttendeeDto> Attendees,
    int LinkCount,
    int AttachmentCount);
