namespace ShipLean.Contracts.TaskChanges;

// A commit sent while the code host was limiting ShipLean's requests: it waits in the commit queue and is put on the item
// without anyone sending it again. Sha is as it was sent (it may be a prefix). TryAt is the earliest the queue reads it.
public sealed record QueuedCommit(RepoRef Repo, string Sha, DateTimeOffset TryAt);
