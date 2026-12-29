using ShipLean.Application.Features.WorkItems;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Contracts.WorkItems.Reads.Tree;
using ShipLean.Core;

namespace ShipLean.Application.Features.Mcp.Backlog;

// What review_backlog says about the top of a level's stack. Estimates are asked of story-level items, acceptance criteria
// of stories, a parent of everything below an epic. Likely duplicates compare a row's title with every row of the level
// (WordOverlap): they share at least two words and three quarters of the shorter title's words. In a token project (estimates
// given) an item is unestimated when it has no estimate of its own and no sum under it, and no row has points.
public static class BacklogReviewer
{
    // More than this many rows are not compared against each other.
    public const int CompareCap = 500;

    // A Task with an estimate of its own above this is flagged over_100k.
    public const long OversizedTokens = 100_000;

    public static IReadOnlyList<BacklogFinding> Review(IReadOnlyList<StackRowDto> stack, DateTimeOffset now, int staleDays, int top, IReadOnlyDictionary<Guid, TokenEstimateDto>? estimates = null)
    {
        var compared = stack.Take(CompareCap).Select(row => (Row: row, Words: WordOverlap.Words(row.Title))).ToList();
        return [.. stack.Take(top).Select(row => Finding(row, compared, now, staleDays, estimates))];
    }

    public static BacklogFinding Oversized(OversizedTask task)
        => new(task.Id, task.Key, task.Title, WorkItemTypes.Ref(WorkItemTypeId.Task).Name, task.State, null, null, ["over_100k"], []);

    private static BacklogFinding Finding(StackRowDto row, List<(StackRowDto Row, WordSet Words)> compared, DateTimeOffset now, int staleDays, IReadOnlyDictionary<Guid, TokenEstimateDto>? estimates)
    {
        var flags = new List<string>();
        var estimated = WorkItemTypeRules.IsStoryLevel(row.Type.Id);
        var missing = estimates is null ? row.Points is null : estimates[row.Id] is { Own: null, ChildSum: null };
        if (estimated && missing)
        {
            flags.Add("unestimated");
        }
        if (row.Type.Id == WorkItemTypeId.Story && !row.HasAcceptanceCriteria)
        {
            flags.Add("no_acceptance_criteria");
        }
        if (row.Type.Id != WorkItemTypeId.Epic && row.Parent is null)
        {
            flags.Add("no_parent");
        }

        var days = Math.Max(0, (int)(now - row.ChangedAt).TotalDays);
        if (days >= staleDays)
        {
            flags.Add("stale");
        }

        var mine = WordOverlap.Words(row.Title);
        var duplicates = compared.Where(other => other.Row.Id != row.Id && LooksAlike(mine, other.Words)).Select(other => other.Row.Key).ToList();
        if (duplicates.Count > 0)
        {
            flags.Add("likely_duplicate");
        }

        return new BacklogFinding(row.Id, row.Key, row.Title, row.Type.Name, row.State.Name, estimates is null ? row.Points : null, days, flags, duplicates);
    }

    // The likeness test review_backlog and the duplicate check share.
    public static bool LooksAlike(string title, string otherTitle) => LooksAlike(WordOverlap.Words(title), WordOverlap.Words(otherTitle));

    private static bool LooksAlike(WordSet words, WordSet otherWords)
    {
        var shared = words.Shared(otherWords);
        return shared >= 2 && shared * 4 >= Math.Min(words.Count, otherWords.Count) * 3;
    }
}
