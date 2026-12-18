namespace ShipLean.Contracts.TaskChanges;

// The newest commit of a branch. Sha and CommittedAt are set only when Status is Found. HttpStatus is the failing reply's status;
// RetryIn is set when it is 429 and the host said how long to wait.
public sealed record HeadRead(CommitReadStatus Status, string? Sha, DateTimeOffset? CommittedAt, int? HttpStatus = null, TimeSpan? RetryIn = null);
