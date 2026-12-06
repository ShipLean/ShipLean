namespace ShipLean.Contracts.TaskChanges;

// Queued are the commits the code host would not read yet (it is limiting ShipLean's requests); the queue adds them later.
public sealed record AddCommitsOutcome(IReadOnlyList<TaskCommit> Added, IReadOnlyList<TaskCommit> Skipped, IReadOnlyList<QueuedCommit> Queued);
