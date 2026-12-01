namespace ShipLean.Contracts.Meetings;

// Adds a meeting with no links. Attendees are the names as transcribed; the server matches each to a project member.
public sealed record AddMeetingRequest(
    string Title,
    DateTimeOffset StartedAt,
    int? DurationMinutes,
    string? Source,
    string? Transcript,
    string? Summary,
    IReadOnlyList<string>? Attendees);
