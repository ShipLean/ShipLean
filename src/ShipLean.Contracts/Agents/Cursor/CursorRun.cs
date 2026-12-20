namespace ShipLean.Contracts.Agents.Cursor;

// GET /v1/agents/{id}/runs/{runId}: the polling fallback when the stream is unavailable. Status is RUNNING, FINISHED, ERROR or CANCELLED.
public sealed record CursorRun(string Status, string? Summary);
