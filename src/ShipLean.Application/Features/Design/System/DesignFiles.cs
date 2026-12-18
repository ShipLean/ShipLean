namespace ShipLean.Application.Features.Design;

// Paths: every file of the commit. Texts: path to content, only for files that were read.
public sealed record DesignFiles(IReadOnlySet<string> Paths, bool Truncated, IReadOnlyDictionary<string, string> Texts);
