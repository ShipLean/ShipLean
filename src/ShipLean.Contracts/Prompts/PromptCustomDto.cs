namespace ShipLean.Contracts.Prompts;

// BaseText is the built-in this version started from, for the editor's live diff. Waiting is set when this version is behind the current
// built-in and that change has not been kept, in use or not.
public sealed record PromptCustomDto(int Number, string Text, bool InUse, string By, string AtLabel, string Note, string BaseLabel, string BaseText,
    IReadOnlyList<PromptFileDto> Files, IReadOnlyList<PromptFileDto> BaseFiles, PromptWaitingDto? Waiting);
