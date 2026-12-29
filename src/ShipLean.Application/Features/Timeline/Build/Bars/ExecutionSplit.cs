using ShipLean.Contracts.Views.Timeline;
using ShipLean.Core;

namespace ShipLean.Application.Features.Timeline.Build.Bars;

// Splits an execution into building, waiting for merge, between tasks and left open (TimelineSplitDto). Pure.
internal static class ExecutionSplit
{
    // Work is when a started task was open; a commit of a task with no recorded start is a span of no length. MoreToStart: an open
    // story still has a task nobody started, so time after the last work is a pause, not a Feature left open.
    public static TimelineSplitDto Of(
        IEnumerable<(DateTimeOffset Start, DateTimeOffset End)> work, IReadOnlyList<DateTimeOffset> merges, DateTimeOffset start, DateTimeOffset stop, bool moreToStart)
    {
        var (building, merging, between, leftOpen) = (TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);
        var at = start;
        foreach (var span in work.Where(span => span.Start < stop).OrderBy(span => span.Start))
        {
            if (span.Start > at)
            {
                between += AfterMerge(at, span.Start);
                at = span.Start;
            }

            var end = span.End < stop ? span.End : stop;
            if (end > at)
            {
                building += end - at;
                at = end;
            }
        }

        if (stop > at)
        {
            var rest = AfterMerge(at, stop);
            if (moreToStart)
            {
                between += rest;
            }
            else
            {
                leftOpen += rest;
            }
        }

        return new TimelineSplitDto(Span(building), Span(merging), Span(between), Span(leftOpen));

        // Counts the gap up to its last merge as waiting for merge and returns what is left of it.
        TimeSpan AfterMerge(DateTimeOffset from, DateTimeOffset to)
        {
            var merged = merges.Where(merge => merge > from && merge <= to).Select(merge => (DateTimeOffset?)merge).Max() ?? from;
            merging += merged - from;
            return to - merged;
        }
    }

    private static TimelineSpanDto Span(TimeSpan length) => new(TimelineLens.Round(length.TotalHours), DisplayDate.Duration(length.TotalHours));
}
