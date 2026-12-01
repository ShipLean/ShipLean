namespace ShipLean.Contracts.Meetings;

// Sets the attendee at Position to a project member, or back to plain text when MemberId is null.
public sealed record MeetingAttendeeChange(int Position, Guid? MemberId);
