namespace ShipLean.Contracts.TaskChanges;

// Every file path of a commit, files only. Truncated: the host did not list everything. Paths is empty unless Status is Found.
// HttpStatus is the failing reply's status; RetryIn is set when it is 429 and the host said how long to wait.
public sealed record TreeRead(CommitReadStatus Status, IReadOnlyList<string> Paths, bool Truncated, int? HttpStatus = null, TimeSpan? RetryIn = null);
