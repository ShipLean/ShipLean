namespace ShipLean.Contracts.Agents.Cursor;

// One model Cursor offers a connection's key: GET api/instance/agent-connections/{id}/cursor-models.
public sealed record CursorModelDto(string Id, string Name);
