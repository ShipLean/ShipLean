using ShipLean.Application.Features.Prompts.Files;
using ShipLean.Application.Features.Prompts.Writes;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Updates;

// FileChanges is every file the built-in changed, base against new built-in. Problem says why the merged list can't be saved.
public sealed record PromptFileMergeResult(
    IReadOnlyList<PromptFile> Files, IReadOnlyList<PromptFileUpdateDto> FileChanges, bool Clean, string? Problem);

// Merges a built-in update into a custom version's files, one name at a time (D11). Names that match ignoring case are the same file,
// and a missing file counts as a value.
public static class PromptFileMerge
{
    public static PromptFileMergeResult Merge(IReadOnlyList<PromptFile> baseFiles, IReadOnlyList<PromptFile> mine, IReadOnlyList<PromptFile> theirs)
    {
        var baseByName = ByName(baseFiles);
        var mineByName = ByName(mine);
        var theirsByName = ByName(theirs);
        var needsYou = new Dictionary<string, PromptFileNeedsYou>(StringComparer.OrdinalIgnoreCase);
        var merged = new List<PromptFile>();

        // Yours in your order, then the new ones in the built-in's. A name only the base has was removed by both.
        foreach (var name in mine.Concat(theirs).Select(file => file.Name).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var (file, why) = MergeOne(baseByName.GetValueOrDefault(name), mineByName.GetValueOrDefault(name), theirsByName.GetValueOrDefault(name));
            if (file is not null)
            {
                merged.Add(file);
            }

            if (why is { } reason)
            {
                needsYou[name] = reason;
            }
        }

        var changes = PromptFileDiff.Changes(baseFiles, theirs)
            .Select(change => new PromptFileUpdateDto(change.Name, change.Change, change.Patch, change.Added, change.Removed,
                needsYou.TryGetValue(change.Name, out var reason) ? reason : null))
            .ToList();
        return new PromptFileMergeResult(merged, changes, needsYou.Count == 0, Problem(merged));
    }

    private static (PromptFile? File, PromptFileNeedsYou? NeedsYou) MergeOne(PromptFile? original, PromptFile? mine, PromptFile? theirs)
    {
        if (mine == theirs || original == mine)
        {
            return (theirs, null);
        }

        if (original == theirs)
        {
            return (mine, null);
        }

        if (mine is null)
        {
            return (theirs, PromptFileNeedsYou.YouRemoved);
        }

        if (theirs is null)
        {
            return (mine, PromptFileNeedsYou.BuiltInRemoved);
        }

        var text = PromptMerge.Merge(original?.Text ?? string.Empty, mine.Text, theirs.Text);
        // New capitals in your name stay; otherwise the built-in's name is taken.
        var name = original is not null && original.Name == mine.Name ? theirs.Name : mine.Name;
        return (new PromptFile(name, text.Text), text.Clean ? null : PromptFileNeedsYou.BothChanged);
    }

    // The rules a save checks (C1 and the agent sections), so Apply is never offered for a list a save would refuse.
    private static string? Problem(IReadOnlyList<PromptFile> files)
    {
        try
        {
            PromptFileRules.Check(files);
            return null;
        }
        catch (ApiException refused)
        {
            return refused.Message;
        }
    }

    private static Dictionary<string, PromptFile> ByName(IReadOnlyList<PromptFile> files)
        => files.ToDictionary(file => file.Name, StringComparer.OrdinalIgnoreCase);
}
