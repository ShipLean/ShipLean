namespace ShipLean.Contracts.Prompts;

// The whole prompt a save writes: the text and every file.
public sealed record PromptSaveContent(string Text, IReadOnlyList<PromptFile> Files);

// C3: what a save would do, without writing. PreviewAsync throws exactly what IPromptWrites.SaveAsync throws for the same input,
// in the same order (note, text, expected, the ticked built-in, then "Nothing changed"). Files null keeps those of the version in use.
// TookInBuiltIn is PromptSaveDto's: a ticked save of a waiting version may change nothing. Warnings is pure: the apply result returns it, computed before the write.
public interface IPromptSavePreview
{
    Task<PromptSavePreviewDto> PreviewAsync(Guid projectId, PromptKey key, string text, string note, PromptBase expected,
        IReadOnlyList<PromptFile>? files = null, string? tookInBuiltIn = null, CancellationToken cancellationToken = default);

    // A save that names only what changes, made whole from the version in use: a null text keeps its text, `files` adds or
    // replaces by name ignoring case, `removeFiles` drops, and every other file is kept. Refuses a stale `expected`.
    Task<PromptSaveContent> MergeAsync(
        Guid projectId, PromptKey key, string? text, IReadOnlyList<PromptFile>? files, IReadOnlyList<string>? removeFiles, PromptBase expected,
        CancellationToken cancellationToken = default);

    IReadOnlyList<PromptWarningDto> Warnings(PromptKey key, string text, IReadOnlyList<PromptFile>? files = null);
}
