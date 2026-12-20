namespace ShipLean.Contracts.Agents.Cursor;

// The one-hour token POST /v1/sub-tokens mints for one person.
public sealed record CursorSubToken(string Token, DateTimeOffset ExpiresAt);
