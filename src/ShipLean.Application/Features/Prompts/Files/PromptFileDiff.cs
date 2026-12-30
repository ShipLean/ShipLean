using ShipLean.Application.Features.Prompts.Updates;
using ShipLean.Contracts.Prompts;

namespace ShipLean.Application.Features.Prompts.Files;

// What changed between two lists of files (C4). Names that match ignoring case are the same file, so a rename is a removal and an addition.
public static class PromptFileDiff
{
    private const int NamedInLabel = 2;

    // In the order of `to`, then the removed ones in the order of `from`.
    public static IReadOnlyList<PromptFileChangeDto> Changes(IReadOnlyList<PromptFile> from, IReadOnlyList<PromptFile> to)
        => [.. Pairs(from, to).Select(pair => Change(pair.Name, pair.Change, pair.From, pair.To))];

    // A version's filesLabel: "stage.py added, scenes.md changed, 2 more"; "no files" when there are none and none went; "" when nothing changed.
    // Names and kinds only: history labels every version, so no patch is built.
    public static string Label(IReadOnlyList<PromptFile> from, IReadOnlyList<PromptFile> to)
    {
        var changes = Pairs(from, to);
        if (changes.Count == 0)
        {
            return to.Count == 0 ? "no files" : string.Empty;
        }

        var label = string.Join(", ", changes.Take(NamedInLabel).Select(change => $"{change.Name} {Word(change.Change)}"));
        return changes.Count > NamedInLabel ? $"{label}, {changes.Count - NamedInLabel} more" : label;
    }

    private static List<(string Name, PromptFileChange Change, string From, string To)> Pairs(IReadOnlyList<PromptFile> from, IReadOnlyList<PromptFile> to)
    {
        var before = from.ToDictionary(file => file.Name, StringComparer.OrdinalIgnoreCase);
        var kept = to.Select(file => file.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var changes = new List<(string Name, PromptFileChange Change, string From, string To)>();
        foreach (var file in to)
        {
            if (!before.TryGetValue(file.Name, out var old))
            {
                changes.Add((file.Name, PromptFileChange.Added, string.Empty, file.Text));
            }
            else if (old != file)
            {
                changes.Add((file.Name, PromptFileChange.Changed, old.Text, file.Text));
            }
        }

        changes.AddRange(from.Where(file => !kept.Contains(file.Name))
            .Select(file => (file.Name, PromptFileChange.Removed, file.Text, string.Empty)));
        return changes;
    }

    private static PromptFileChangeDto Change(string name, PromptFileChange change, string from, string to)
    {
        var patch = PromptDiff.Patch(from, to);
        var lines = patch.Split('\n');
        return new PromptFileChangeDto(name, change, patch, lines.Count(line => line.StartsWith('+')), lines.Count(line => line.StartsWith('-')));
    }

    private static string Word(PromptFileChange change) => change switch
    {
        PromptFileChange.Added => "added",
        PromptFileChange.Changed => "changed",
        _ => "removed",
    };
}
