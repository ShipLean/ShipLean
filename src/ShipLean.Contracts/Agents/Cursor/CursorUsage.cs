namespace ShipLean.Contracts.Agents.Cursor;

public sealed record CursorUsage(long InputTokens, long OutputTokens, decimal? CostUsd);
