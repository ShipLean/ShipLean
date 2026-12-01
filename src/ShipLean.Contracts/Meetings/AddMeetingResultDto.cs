namespace ShipLean.Contracts.Meetings;

public sealed record AddMeetingResultDto(MeetingDto Meeting, IReadOnlyList<AttendeeMatchDto> AttendeeMatches);
