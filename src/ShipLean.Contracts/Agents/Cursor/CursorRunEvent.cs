namespace ShipLean.Contracts.Agents.Cursor;

// One event of a run's SSE stream. Kind is the SSE event name (thought, action, response, error, status); Text is the event's text when
// it has one; Status is set on a status event (RUNNING, FINISHED, ERROR, CANCELLED).
public sealed record CursorRunEvent(string Kind, string? Text, string? Status);
