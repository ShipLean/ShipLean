namespace ShipLean.Contracts.TaskChanges;

// Every file path of a commit, files only. Truncated: the host did not list everything. Paths is empty unless Status is Found.
public sealed record TreeRead(CommitReadStatus Status, IReadOnlyList<string> Paths, bool Truncated);
