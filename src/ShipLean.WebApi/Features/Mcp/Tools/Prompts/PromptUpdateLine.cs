using System.Text.Json.Serialization;
using ShipLean.Contracts.Prompts;

namespace ShipLean.WebApi.Features.Mcp.Tools.Prompts;

// A waiting built-in update, as prompts returns it. BuiltIn is the ref that keep_prompt and save_prompt's took_in_built_in take. Change is
// the built-in's own patch (empty when only files changed); MergedText is the version in use with it merged in, with conflict markers where
// both changed a line. AppliesCleanly covers the text and the files; Problem says why the merged result can't be saved as it is.
internal sealed record PromptUpdateLine(
    [property: JsonPropertyName("changed_on")] string ChangedOn,
    [property: JsonPropertyName("built_in")] string BuiltIn,
    [property: JsonPropertyName("change")] string Change,
    [property: JsonPropertyName("merged_text")] string MergedText,
    [property: JsonPropertyName("applies_cleanly")] bool AppliesCleanly,
    [property: JsonPropertyName("problem")] string? Problem,
    [property: JsonPropertyName("files")] IReadOnlyList<PromptUpdateFileLine> Files)
{
    public static PromptUpdateLine From(string builtInRef, PromptUpdateDto update)
        => new(
            update.ChangedLabel, builtInRef, update.Patch, update.MergedText, update.AppliesCleanly, update.MergedProblem,
            [.. update.FileChanges.Select(change => PromptUpdateFileLine.From(change, update.MergedFiles))]);
}

// A file the built-in changed, or one that needs the reader. NeedsYou is null when it merges by itself; MergedText is null when the merged
// list has no file of that name.
internal sealed record PromptUpdateFileLine(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("change")] string Change,
    [property: JsonPropertyName("patch")] string Patch,
    [property: JsonPropertyName("needs_you")] string? NeedsYou,
    [property: JsonPropertyName("merged_text")] string? MergedText)
{
    public static PromptUpdateFileLine From(PromptFileUpdateDto change, IReadOnlyList<PromptFileDto> merged)
        => new(
            change.Name, PromptArgs.Wire(change.Change), change.Patch, change.NeedsYou is { } why ? PromptArgs.Wire(why) : null,
            merged.FirstOrDefault(file => string.Equals(file.Name, change.Name, StringComparison.OrdinalIgnoreCase))?.Text);
}
