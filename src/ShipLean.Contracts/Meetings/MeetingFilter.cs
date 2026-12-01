namespace ShipLean.Contracts.Meetings;

// The Meetings page filters. Attendee matches a name as transcribed or a member's name; Unlinked keeps meetings with no links;
// Words matches the title and summary only.
public sealed record MeetingFilter(DateTimeOffset? From, DateTimeOffset? To, string? Attendee, bool Unlinked, string? Words);
