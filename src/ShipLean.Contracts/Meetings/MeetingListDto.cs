namespace ShipLean.Contracts.Meetings;

// The meetings that match a filter, newest first. Total counts every match.
public sealed record MeetingListDto(IReadOnlyList<MeetingListItemDto> Items, int Total);
