namespace ShipLean.Contracts.Meetings;

// A meeting on the other end of a link, as work item reads and briefs show it: never the transcript.
public sealed record LinkedMeetingDto(string Key, string Title, DateTimeOffset StartedAt, string StartedAtLabel, string? Summary);
