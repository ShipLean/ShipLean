namespace ShipLean.Contracts.Meetings;

// A row of the Meetings page. The list is newest first, so rows of one week are consecutive and the client starts a group
// wherever WeekLabel changes. The labels are made on the server in the viewer's zone; SummaryLine is the summary's first
// line (at most 140 characters, cut with an ellipsis), null when there is no summary.
public sealed record MeetingListItemDto(
    string Key,
    string Title,
    DateTimeOffset StartedAt,
    string StartedAtLabel,
    string WeekLabel,
    string? SummaryLine,
    int? DurationMinutes,
    MeetingSource? Source,
    string? ExternalId,
    IReadOnlyList<MeetingAttendeeDto> Attendees,
    int LinkCount,
    int AttachmentCount);
