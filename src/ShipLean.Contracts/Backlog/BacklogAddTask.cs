namespace ShipLean.Contracts.Backlog;

public sealed record BacklogAddTask(string Title, decimal? Points, long? EstimateTokens = null);
