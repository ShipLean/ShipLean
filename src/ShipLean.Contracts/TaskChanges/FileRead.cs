namespace ShipLean.Contracts.TaskChanges;

// A file at a git ref. Missing: the repository can be read but the file, or the ref, is not there. Text is the content as
// UTF-8 (a binary file reads as text too: a caller that only needs to know it exists ignores it).
public sealed record FileRead(CommitReadStatus Status, string? Text);
