using ShipLean.Application.Features.Timeline.Build.Bars;
using ShipLean.Application.Features.Timeline.Facts;
using ShipLean.Contracts.Delays;
using ShipLean.Core;

namespace ShipLean.Application.Features.Timeline.Delays;

// Adds up a Feature's waits of each kind and keeps the kinds that FeatureDelayRule calls a delay. Hours stay unrounded until they
// are put in the result. Pure.
public static class FeatureDelayBuilder
{
    private const int MaxWaits = 10;

    // Execution is null for a Feature that never started.
    public static FeatureDelays Build(
        TimelineFeatureFact feature,
        (TimeSpan Building, IReadOnlyList<ExecutionGap> Gaps, IReadOnlyList<(string Task, DateTimeOffset From, DateTimeOffset To)> Blocked)? execution)
    {
        if (execution is not var (building, gaps, blocked))
        {
            return new FeatureDelays(feature.Id, 0, 0, []);
        }

        var waiting = Total(gaps.Select(gap => gap.To - gap.From));
        var build = building.TotalHours + waiting;
        var waits = gaps.Select(gap => (gap.Kind, Wait: Wait(gap)))
            .Concat(MergeOverlaps(blocked).Select(wait => (Kind: FeatureDelayKind.Blocked, Wait: wait)));
        var delays = waits.GroupBy(wait => wait.Kind, wait => wait.Wait)
            .Select(kind => (Kind: kind.Key, Hours: Total(kind.Select(wait => wait.To - wait.From)), Waits: kind))
            .Where(kind => FeatureDelayRule.IsDelay(kind.Hours, build))
            .OrderByDescending(kind => kind.Hours)
            .Select(kind => new FeatureDelay(
                feature.Id, feature.Key, feature.Title, kind.Kind, TimelineLens.Round(kind.Hours), DisplayDate.Duration(kind.Hours),
                Math.Round(kind.Hours / build, 2, MidpointRounding.AwayFromZero),
                [.. kind.Waits.OrderByDescending(wait => wait.To - wait.From).ThenBy(wait => wait.From).Take(MaxWaits)]))
            .ToList();
        return new FeatureDelays(feature.Id, TimelineLens.Round(build), TimelineLens.Round(waiting), delays);
    }

    private static double Total(IEnumerable<TimeSpan> lengths) => lengths.Aggregate(TimeSpan.Zero, (sum, length) => sum + length).TotalHours;

    private static FeatureDelayWait Wait(ExecutionGap gap)
    {
        IReadOnlyList<string> keys = gap.Merge?.ItemKeys ?? [.. new[] { gap.TaskBefore, gap.TaskAfter }.OfType<string>().Distinct()];
        return Wait(gap.From, gap.To, gap.Merge?.Url, keys);
    }

    private static FeatureDelayWait Wait(DateTimeOffset from, DateTimeOffset to, string? pullRequestUrl, IReadOnlyList<string> itemKeys)
    {
        var hours = (to - from).TotalHours;
        return new FeatureDelayWait(from, to, TimelineLens.Round(hours), DisplayDate.Duration(hours), pullRequestUrl, itemKeys);
    }

    // Time when several tasks were Blocked counts once: one wait that lists every task in it.
    private static IEnumerable<FeatureDelayWait> MergeOverlaps(IReadOnlyList<(string Task, DateTimeOffset From, DateTimeOffset To)> blocked)
    {
        var merged = new List<(DateTimeOffset From, DateTimeOffset To, List<string> Tasks)>();
        foreach (var period in blocked.OrderBy(period => period.From).ThenBy(period => period.Task, StringComparer.Ordinal))
        {
            if (merged.Count == 0 || period.From > merged[^1].To)
            {
                merged.Add((period.From, period.To, [period.Task]));
                continue;
            }

            var last = merged[^1];
            last.Tasks.Add(period.Task);
            merged[^1] = (last.From, period.To > last.To ? period.To : last.To, last.Tasks);
        }

        return merged.Select(wait => Wait(wait.From, wait.To, null, [.. wait.Tasks.Distinct()]));
    }
}
