namespace ShipLean.Contracts.Meetings;

// What happened to one attendee name. Matched means exactly one member fit and MemberId and MemberName are set. Candidates is how
// many members fit: 0 or 2 and more leave the name as text, never a guess.
public sealed record AttendeeMatchDto(string Name, bool Matched, Guid? MemberId, string? MemberName, int Candidates);
