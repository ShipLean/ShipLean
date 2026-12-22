namespace ShipLean.Contracts.Agents.Cursor;

// One event of a run's SSE stream. Kind is the SSE event name (thought, action, response, error, status); Text is the event's text when
// it has one; Status is set on a status event (RUNNING, FINISHED, ERROR, CANCELLED). Id is the SSE message id when the stream sent one, so two identical
// texts in one run are two events and a replayed event is the same one.
public sealed record CursorRunEvent(string Kind, string? Text, string? Status, string? Id = null);
