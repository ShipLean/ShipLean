namespace ShipLean.Application.Features.AgentDispatch.Cursor;

// One Server-Sent Event: the id field (the resume point), the event name ("message" when the block has none) and the data lines joined by "\n".
public sealed record SseMessage(string? Id, string Event, string Data);
