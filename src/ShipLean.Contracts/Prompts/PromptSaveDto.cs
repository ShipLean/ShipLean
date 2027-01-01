namespace ShipLean.Contracts.Prompts;

// Files null keeps the files of the version in use. BasedOn is the InUseRef the page showed; BuiltIn the BuiltInRef an update
// was reviewed against. TookInBuiltIn is the BuiltInRef the person ticked as taken in, null when unticked. FromVersion is the version the
// text started from while the built-in is in use.
public sealed record PromptSaveDto(
    string Text, string Note, PromptVersionSource Source, IReadOnlyList<PromptFile>? Files = null, string? BasedOn = null, string? BuiltIn = null,
    string? TookInBuiltIn = null, int? FromVersion = null);
