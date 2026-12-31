namespace ShipLean.Contracts.Prompts;

// Files null keeps the files of the version in use. BasedOn is the InUseRef the page showed; BuiltIn the BuiltInRef an update
// was reviewed against.
public sealed record PromptSaveDto(
    string Text, string Note, PromptVersionSource Source, IReadOnlyList<PromptFile>? Files = null, string? BasedOn = null, string? BuiltIn = null);
