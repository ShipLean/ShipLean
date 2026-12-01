namespace ShipLean.Contracts.Meetings;

// One attendee of a meeting. Name is the speaker name exactly as transcribed and is always set, so a member can be turned back
// into text. MemberId and MemberName are both set when the attendee is a project member, both null when it is plain text.
public sealed record MeetingAttendeeDto(int Position, string Name, Guid? MemberId, string? MemberName);
