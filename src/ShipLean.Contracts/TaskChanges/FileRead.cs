namespace ShipLean.Contracts.TaskChanges;

// A file at a git ref. Missing: the repository can be read but the file, or the ref, is not there. Text is the content as
// UTF-8 (a binary file reads as text too: a caller that only needs to know it exists ignores it). HttpStatus is the failing reply's
// status; RetryIn is set when it is 429 and the host said how long to wait.
public sealed record FileRead(CommitReadStatus Status, string? Text, int? HttpStatus = null, TimeSpan? RetryIn = null);
