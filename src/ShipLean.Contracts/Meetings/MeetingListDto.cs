namespace ShipLean.Contracts.Meetings;

// The meetings that match a filter, newest first. Total counts every match. TextAttendees are the distinct names kept as text
// (attendees with no member) across all of the project's meetings, whatever the filter: the attendee filter offers them next to the members.
public sealed record MeetingListDto(IReadOnlyList<MeetingListItemDto> Items, int Total, IReadOnlyList<string> TextAttendees);
