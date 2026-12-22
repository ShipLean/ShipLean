namespace ShipLean.Contracts.Agents.Cursor;

// POST /v1/agents/{id}/runs: a comment on a live session. Steer is true while a run is active (delivery "steer").
public sealed record CursorRunCreate(string Text, bool Steer);
