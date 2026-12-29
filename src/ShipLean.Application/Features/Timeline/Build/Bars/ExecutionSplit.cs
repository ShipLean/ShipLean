using ShipLean.Application.Features.Timeline.Facts;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Views.Timeline;
using ShipLean.Core;

namespace ShipLean.Application.Features.Timeline.Build.Bars;

// Splits an execution into building, waiting for merge, between tasks and left open (TimelineSplitDto). Pure.
internal static class ExecutionSplit
{
    // Work is when a started task was open; a commit of a task with no recorded start is a span of no length. MoreToStart: an open
    // story still has a task nobody started, so time after the last work is a pause, not a Feature left open.
    // Building is unrounded; the gaps are the two kinds of waiting, in time order.
    public static (TimelineSplitDto Split, TimeSpan Building, IReadOnlyList<ExecutionGap> Gaps) Of(
        IEnumerable<(DateTimeOffset Start, DateTimeOffset End, string Task)> work, IReadOnlyList<TimelineMergeFact> merges,
        DateTimeOffset start, DateTimeOffset stop, bool moreToStart)
    {
        var gaps = new List<ExecutionGap>();
        string? before = null;
        var (building, merging, between, leftOpen) = (TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);
        var at = start;
        foreach (var span in work.Where(span => span.Start < stop).OrderBy(span => span.Start))
        {
            if (span.Start > at)
            {
                between += Pause(span.Start, AfterMerge(at, span.Start, span.Task), span.Task);
                at = span.Start;
                before = span.Task;
            }

            var end = span.End < stop ? span.End : stop;
            if (end == at)
            {
                // A first task that started and ended at the same instant is still the one before the next pause.
                before ??= span.Task;
            }

            if (end > at)
            {
                building += end - at;
                at = end;
                before = span.Task;
            }
        }

        if (stop > at)
        {
            var rest = AfterMerge(at, stop, null);
            if (moreToStart)
            {
                between += Pause(stop, rest, null);
            }
            else
            {
                leftOpen += rest;
            }
        }

        var split = new TimelineSplitDto(Span(building), Span(merging), Span(between), Span(leftOpen));
        return (split, building, gaps);

        // Counts the gap up to its last merge as waiting for merge and returns what is left of it. Each time something merged ends a
        // gap of its own, so a long wait names the pull request it was for and not one that merged just after.
        TimeSpan AfterMerge(DateTimeOffset from, DateTimeOffset to, string? after)
        {
            var reached = from;
            foreach (var merge in merges.Where(merge => merge.At > from && merge.At <= to).OrderBy(merge => merge.At).DistinctBy(merge => merge.At))
            {
                gaps.Add(new ExecutionGap(FeatureDelayKind.WaitingForMerge, reached, merge.At, merge, before, after));
                reached = merge.At;
            }

            merging += reached - from;
            return to - reached;
        }

        // The end of a gap that nothing merged in: the last rest of it, up to to.
        TimeSpan Pause(DateTimeOffset to, TimeSpan rest, string? after)
        {
            if (rest > TimeSpan.Zero)
            {
                gaps.Add(new ExecutionGap(FeatureDelayKind.BetweenTasks, to - rest, to, null, before, after));
            }

            return rest;
        }
    }

    private static TimelineSpanDto Span(TimeSpan length) => new(TimelineLens.Round(length.TotalHours), DisplayDate.Duration(length.TotalHours));
}
