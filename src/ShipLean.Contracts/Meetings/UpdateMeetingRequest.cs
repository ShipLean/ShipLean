namespace ShipLean.Contracts.Meetings;

// Revision is the one the caller read; a stale one is a 409 ConflictDto. A null field is left as it is; an empty Transcript or
// Summary clears it. The start is either StartedAt (an instant) or StartedLocalDate ("yyyy-MM-dd") with StartedLocalTime ("HH:mm"), read in
// the viewer's zone (what a browser form sends without a Date object); both local parts come together, and not with StartedAt. A Transcript or Summary change is a hard overwrite that cannot be undone.
// Source is a MeetingSource value in any case; null leaves it, blank clears it. ExternalId as Source: null leaves it, blank clears it; one already on another meeting of the project is a 409 conflict.
public sealed record UpdateMeetingRequest(
    int Revision,
    string? Title,
    DateTimeOffset? StartedAt,
    int? DurationMinutes,
    string? Source,
    string? Summary,
    string? Transcript,
    IReadOnlyList<MeetingAttendeeChange>? Attendees,
    string? StartedLocalDate = null,
    string? StartedLocalTime = null,
    string? ExternalId = null);
