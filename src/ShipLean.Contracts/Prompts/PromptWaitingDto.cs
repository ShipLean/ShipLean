namespace ShipLean.Contracts.Prompts;

// The built-in change a version has not taken in: from the built-in it started from to the current one. Patch is empty when only
// files changed; FileChanges is every built-in file that changed.
public sealed record PromptWaitingDto(string ChangedLabel, string Patch, IReadOnlyList<PromptFileChangeDto> FileChanges);
