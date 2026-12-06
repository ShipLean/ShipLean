namespace ShipLean.Contracts.TaskChanges;

// RetryIn is set when HttpStatus is 429 and the host said how long to wait.
public sealed record CommitRead(CommitReadStatus Status, CommitMeta? Meta, int? HttpStatus, TimeSpan? RetryIn = null);
