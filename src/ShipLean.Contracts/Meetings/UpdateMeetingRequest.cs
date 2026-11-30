namespace ShipLean.Contracts.Meetings;

// Revision is the one the caller read; a stale one is a 409 ConflictDto. A null field is left as it is; an empty Transcript or
// Summary clears it. A Transcript or Summary change is a hard overwrite that cannot be undone.
public sealed record UpdateMeetingRequest(
    int Revision,
    string? Title,
    DateTimeOffset? StartedAt,
    int? DurationMinutes,
    string? Source,
    string? Summary,
    string? Transcript,
    IReadOnlyList<MeetingAttendeeChange>? Attendees);
