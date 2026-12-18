namespace ShipLean.Contracts.TaskChanges;

// The newest commit of a branch. Sha and CommittedAt are set only when Status is Found.
public sealed record HeadRead(CommitReadStatus Status, string? Sha, DateTimeOffset? CommittedAt);
