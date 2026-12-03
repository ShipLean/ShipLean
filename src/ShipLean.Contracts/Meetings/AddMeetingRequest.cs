namespace ShipLean.Contracts.Meetings;

// Adds a meeting with no links. Attendees are the names as transcribed; the server matches each to a project member. ExternalId is the
// meeting's ID in the tool it came from: Source names that tool, a MeetingSource value in any case ("plaud", "Plaud"); anything else is a
// validation error. at most one meeting that is not removed has it in a project (SHIP-2418).
public sealed record AddMeetingRequest(
    string Title,
    DateTimeOffset StartedAt,
    int? DurationMinutes,
    string? Source,
    string? Transcript,
    string? Summary,
    IReadOnlyList<string>? Attendees,
    string? ExternalId = null);
