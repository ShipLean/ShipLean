namespace ShipLean.Contracts.Prompts;

// FileChanges is every file the built-in changed and any other that needs you. AppliesCleanly is true only when the text and every
// file apply cleanly and MergedProblem (why the merged result can't be saved) is null.
public sealed record PromptUpdateDto(
    string ChangedLabel,
    string BaseLabel,
    string Patch,
    bool AppliesCleanly,
    string MergedText,
    IReadOnlyList<PromptFileUpdateDto> FileChanges,
    IReadOnlyList<PromptFileDto> MergedFiles,
    bool TextAppliesCleanly,
    string? MergedProblem);
