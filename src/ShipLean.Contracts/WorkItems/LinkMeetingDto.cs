namespace ShipLean.Contracts.WorkItems;

// The meeting at the other end of a link: its start (to order meetings newest first), the start as a label in the viewer's zone,
// and its summary (shown on hover; never the transcript).
public sealed record LinkMeetingDto(DateTimeOffset StartedAt, string StartedAtLabel, string? Summary);
