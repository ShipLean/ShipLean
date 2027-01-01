using ShipLean.Application.Features.Timeline.Build.Bars;
using ShipLean.Application.Features.Timeline.Facts;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Views.Timeline;
using ShipLean.Core;

namespace ShipLean.Application.Features.Timeline.Build;

// Turns the facts into the header, key dates, gaps, execution, scale, story brackets and task bars, in the viewer's zone. Pure.
public static class TimelineBars
{
    public static TimelineBarsPart Build(TimelineFacts facts, DateTimeOffset asOf, TimeZoneInfo zone)
    {
        var lens = new TimelineLens(asOf, zone, facts.People);
        var feature = facts.Feature;
        var header = new TimelineFeatureDto(
            feature.Id, feature.Key, feature.Title, feature.StateName, feature.StateCategory,
            feature.Epic is null ? null : new TimelineEpicDto(feature.Epic.Key, feature.Epic.Title));

        var (parents, traces) = Traces(facts);
        var tasks = traces.Select(t => t.Task).ToList();
        var traced = traces.Where(t => t.Trace is not null).Select(t => (t.Task, Trace: t.Trace!)).ToList();

        var finish = TimelineKeyDates.FinishMove(facts);
        var scale = TimelineScaleBuilder.Build(
            lens, facts, traced.Count == 0 ? null : traced.Min(t => t.Trace.Anchor), LastWork(facts, traced),
            traced.Any(t => t.Trace.End is null), finish?.At);

        var bars = new Dictionary<string, TimelineBarDto>(StringComparer.Ordinal);
        foreach (var (task, trace) in traced)
        {
            bars[task.Key] = Bar(lens, facts, task, trace);
        }

        var stories = new List<TimelineStoryDto>();
        var notStarted = new List<TimelineNotStartedDto>();
        foreach (var parent in parents)
        {
            var children = traced.Where(t => t.Task.ParentKey == parent.Key).OrderBy(t => t.Trace.Anchor).ThenBy(t => t.Task.Key, StringComparer.Ordinal).ToList();
            var idle = traces.Where(t => t.Task.ParentKey == parent.Key && t.Trace is null).Select(t => t.Task).ToList();
            if (children.Count + idle.Count == 0 && parent.StateCategory == StateCategory.Proposed)
            {
                notStarted.Add(new TimelineNotStartedDto(parent.Key, parent.Type, parent.Title, null, lens.User(parent.AssigneeId)));
                continue;
            }

            stories.Add(Bracket(lens, parent, children.Select(c => (c.Trace, LastCommit(facts, c.Task.Key))).ToList(), idle.Count, children.Select(c => c.Task.Key).ToList()));
        }

        // D3: a never-started item has no start move, so its assignee is the assigned person, never an agent.
        notStarted.AddRange(traces.Where(t => t.Trace is null)
            .Select(t => new TimelineNotStartedDto(t.Task.Key, WorkItemTypeId.Task, t.Task.Title, t.Task.ParentKey, lens.User(t.Task.AssigneeId))));

        var ordered = stories.OrderBy(s => s.Start is null ? 1 : 0).ThenBy(s => s.Start).ToList();
        var barList = ordered.SelectMany(s => s.Tasks).Select(key => bars[key]).ToList();

        var firstStart = FirstStart(traced);
        (DateTimeOffset, string, TimelinePersonDto?, string)? execution = firstStart.Trace is null
            ? null
            : (firstStart.Trace.Start!.Value, firstStart.Task.Key, bars[firstStart.Task.Key].Assignee, firstStart.Trace.StartMove!.StateName);
        var dates = TimelineKeyDates.Dates(lens, facts, finish, execution, (parents.Count, tasks.Count));
        var execStart = dates[2].At;
        var execEnd = dates[3].At;
        var calendarDays = execStart is { } s0 ? TimelineLens.Round(((execEnd ?? asOf) - s0).TotalDays) : (double?)null;

        var builtEnd = BuiltEnd(facts, traced, execStart, execEnd);
        var builtHours = (builtEnd - execStart)?.TotalHours;

        return new TimelineBarsPart(
            header, finish is not null, dates, TimelineKeyDates.Gaps(lens, dates),
            new TimelineExecutionDto(
                execStart, execEnd, calendarDays, execStart is { } s1 ? Split(facts, parents, traces, s1, execEnd ?? asOf).Split : null,
                builtEnd, builtHours is { } h ? TimelineLens.Round(h) : null, builtHours is { } h2 ? DisplayDate.Duration(h2) : null),
            scale, ordered, barList, notStarted);
    }

    // What the delays are made from, out of the same walk as the split: the building time, the gaps and each task's Blocked periods
    // within the execution. Null when no task ever started.
    public static (TimeSpan Building, IReadOnlyList<ExecutionGap> Gaps, IReadOnlyList<(string Task, DateTimeOffset From, DateTimeOffset To)> Blocked)? Execution(
        TimelineFacts facts, DateTimeOffset asOf)
    {
        var (parents, traces) = Traces(facts);
        var first = FirstStart([.. traces.Where(t => t.Trace is not null).Select(t => (t.Task, Trace: t.Trace!))]);
        if (first.Trace is null)
        {
            return null;
        }

        var start = first.Trace.Start!.Value;
        var stop = TimelineKeyDates.FinishMove(facts)?.At ?? asOf;
        var (_, building, gaps) = Split(facts, parents, traces, start, stop);
        var blocked = new List<(string Task, DateTimeOffset From, DateTimeOffset To)>();
        foreach (var (task, trace) in traces)
        {
            var periods = trace?.Periods ?? [];
            for (var i = 0; i < periods.Count; i++)
            {
                var from = periods[i].From;
                var to = i + 1 < periods.Count ? periods[i + 1].From : stop;
                to = to < stop ? to : stop;
                if (periods[i].State == TimelinePeriodState.Blocked && to > from)
                {
                    blocked.Add((task.Key, from, to));
                }
            }
        }

        return (building, gaps, blocked);
    }

    // Removed stories and bugs are left out with their tasks; so are removed tasks.
    private static (List<TimelineStoryFact> Parents, List<(TimelineTaskFact Task, TaskTrace? Trace)> Traces) Traces(TimelineFacts facts)
    {
        var parents = facts.Stories.Where(s => s.StateCategory != StateCategory.Removed).ToList();
        var kept = parents.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        var tasks = facts.Tasks.Where(t => t.StateCategory != StateCategory.Removed && kept.Contains(t.ParentKey));
        return (parents, [.. tasks.Select(t => (Task: t, Trace: TaskTrace.Of(t, facts)))]);
    }

    // The task whose start began the execution; a default when none started.
    private static (TimelineTaskFact Task, TaskTrace Trace) FirstStart(List<(TimelineTaskFact Task, TaskTrace Trace)> traced) =>
        traced.Where(t => !t.Trace.Inferred).OrderBy(t => t.Trace.Start).ThenBy(t => t.Task.Key, StringComparer.Ordinal).FirstOrDefault();

    // SHIP-2457: the last thing drawn on a drawn bar's row: its end or diamond, a review or a commit. The axis ends on its day.
    private static DateTimeOffset? LastWork(TimelineFacts facts, List<(TimelineTaskFact Task, TaskTrace Trace)> traced)
    {
        var keys = traced.Select(t => t.Task.Key).ToHashSet(StringComparer.Ordinal);
        return traced.Select(t => t.Trace.End)
            .Concat(facts.Reviews.Where(r => keys.Contains(r.ItemKey)).Select(r => (DateTimeOffset?)r.At))
            .Concat(facts.Commits.Where(c => keys.Contains(c.ItemKey)).Select(c => (DateTimeOffset?)c.CommittedAt))
            .Max();
    }

    private static DateTimeOffset? LastCommit(TimelineFacts facts, string key) =>
        facts.Commits.Where(c => c.ItemKey == key).Select(c => (DateTimeOffset?)c.CommittedAt).Max();

    // When work on a task ended. A task closed without a start may be closed long after it was done (a clean-up closes leftovers), so
    // only a commit up to then says that there was work.
    private static DateTimeOffset? WorkEnd(TaskTrace trace, DateTimeOffset? lastCommit)
    {
        if (!trace.Inferred)
        {
            return trace.End;
        }

        return lastCommit <= trace.End ? lastCommit : null;
    }

    // SHIP-3305: an agent can leave an approved task in Active. Its work ended at the approval, or at its last commit when that is
    // later, so the wait after it still counts as a wait. Only when the newest review approved the task as it stands: it hasn't moved
    // or been blocked since. Null for any other task.
    private static DateTimeOffset? ApprovedEnd(TimelineFacts facts, TimelineTaskFact task, TaskTrace trace, DateTimeOffset? lastCommit)
    {
        if (trace.State != TimelineBarState.InFlight)
        {
            return null;
        }

        var newest = facts.Reviews.Where(r => r.ItemKey == task.Key).MaxBy(r => r.At);
        if (newest is not { Verdict: ReviewVerdict.Approved } || newest.At < trace.Periods[^1].From)
        {
            return null;
        }

        return lastCommit > newest.At ? lastCommit : newest.At;
    }

    // When a task's work ended, for the split and the build time; null while it goes on, or when nothing says that there was work.
    private static DateTimeOffset? TaskEnd(TimelineFacts facts, TimelineTaskFact task, TaskTrace trace)
    {
        var lastCommit = LastCommit(facts, task.Key);
        return WorkEnd(trace, lastCommit) ?? ApprovedEnd(facts, task, trace, lastCommit);
    }

    // SHIP-3340: a finished Feature was built when its last work was done, the last task's end or the last merge, whichever is later. It may
    // be closed long after that, or a pull request may merge after the close. When no task ended and nothing merged, the work went on
    // to the finish, as in the split. Null while the Feature is open, when nothing started, and when it finished before its work started.
    private static DateTimeOffset? BuiltEnd(
        TimelineFacts facts, List<(TimelineTaskFact Task, TaskTrace Trace)> traced, DateTimeOffset? start, DateTimeOffset? finish)
    {
        if (finish is null)
        {
            return null;
        }

        var lastWork = traced.Select(t => TaskEnd(facts, t.Task, t.Trace))
            .Concat((facts.Merges ?? []).Select(merge => (DateTimeOffset?)merge.At))
            .Where(at => at >= start)
            .Max();
        return lastWork ?? (finish >= start ? finish : null);
    }

    // A finished story's never-started tasks are leftovers, not work to come.
    private static bool IsFinished(TimelineStoryFact story) => story.StateCategory is StateCategory.Resolved or StateCategory.Completed;

    private static (TimelineSplitDto Split, TimeSpan Building, IReadOnlyList<ExecutionGap> Gaps) Split(
        TimelineFacts facts, List<TimelineStoryFact> parents, List<(TimelineTaskFact Task, TaskTrace? Trace)> traces, DateTimeOffset start, DateTimeOffset stop)
    {
        var work = new List<(DateTimeOffset, DateTimeOffset, string)>();
        foreach (var (task, trace) in traces)
        {
            if (trace is null)
            {
                continue;
            }

            var end = TaskEnd(facts, task, trace);
            if ((trace.Start ?? end) is { } from)
            {
                work.Add((from, end ?? stop, task.Key));
            }
        }

        var open = parents.Where(p => !IsFinished(p)).Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        return ExecutionSplit.Of(work, facts.Merges ?? [], start, stop, traces.Any(t => t.Trace is null && open.Contains(t.Task.ParentKey)));
    }

    private static TimelineBarDto Bar(TimelineLens lens, TimelineFacts facts, TimelineTaskFact task, TaskTrace trace)
    {
        var assignee = trace.StartMove?.AgentName is { } agent ? TimelineLens.Agent(agent) : lens.User(task.AssigneeId);
        double? hours = trace.Start is { } start ? TimelineLens.Round(((trace.End ?? lens.AsOf) - start).TotalHours) : null;
        var raw = trace.Start is { } s ? ((trace.End ?? lens.AsOf) - s).TotalHours : 0;
        var history = new List<TimelinePeriodDto>();
        for (var i = 0; i < trace.Periods.Count; i++)
        {
            var period = trace.Periods[i];
            var finalOne = i == trace.Periods.Count - 1;
            var endsHere = period.State is TimelinePeriodState.Resolved or TimelinePeriodState.Closed;
            DateTimeOffset? to = null;
            if (!finalOne)
            {
                to = trace.Periods[i + 1].From;
            }
            else if (!endsHere)
            {
                to = lens.AsOf;
            }

            var length = to is { } t ? (t - period.From).TotalHours : (double?)null;
            history.Add(new TimelinePeriodDto(
                period.State, period.StateName, period.From, to, lens.DayTime(period.From),
                length is { } l ? TimelineLens.Round(l) : null, length is { } l2 ? DisplayDate.Duration(l2) : null));
        }

        var reviews = facts.Reviews.Where(r => r.ItemKey == task.Key).OrderBy(r => r.At)
            .Select(r => new TimelineReviewDto(
                r.At, lens.HoursAt(r.At), lens.DayTime(r.At), r.Verdict,
                r.AgentName is { } a ? TimelineLens.Agent(a) : lens.User(r.ByUserId)!, r.Note))
            .ToList();
        var lastCommit = LastCommit(facts, task.Key);
        return new TimelineBarDto(
            task.Key, WorkItemTypeId.Task, task.Title, task.ParentKey, assignee, trace.State, trace.Start, trace.End,
            trace.Start is { } st ? lens.HoursAt(st) : null, trace.End is { } en ? lens.HoursAt(en) : null, hours,
            trace.Start is { } st2 ? lens.DayTime(st2) : null, trace.End is { } en2 ? lens.DayTime(en2) : null,
            trace.Start is null ? null : DisplayDate.Duration(raw), trace.Inferred, false, history, reviews,
            lastCommit, lastCommit is { } lc ? lens.HoursAt(lc) : null, lastCommit is { } lc2 ? lens.DayTime(lc2) : null);
    }

    private static TimelineStoryDto Bracket(TimelineLens lens, TimelineStoryFact story, List<(TaskTrace Trace, DateTimeOffset? LastCommit)> children, int idle, List<string> taskKeys)
    {
        var started = children.Where(c => !c.Trace.Inferred).ToList();
        var start = started.Min(c => c.Trace.Start);
        var allEnded = (idle == 0 || IsFinished(story)) && started.All(c => c.Trace.End is not null);
        var end = start is not null && allEnded ? children.Max(c => WorkEnd(c.Trace, c.LastCommit)) : null;
        double? hours = start is { } s ? TimelineLens.Round(((end ?? lens.AsOf) - s).TotalHours) : null;
        return new TimelineStoryDto(
            story.Key, story.Type, story.Title, lens.User(story.AssigneeId), start, end,
            start is { } x1 ? lens.HoursAt(x1) : null, end is { } x2 ? lens.HoursAt(x2) : null, hours,
            start is { } x3 ? lens.DayTime(x3) : null, end is { } x4 ? lens.DayTime(x4) : null,
            start is { } x5 ? DisplayDate.Duration(((end ?? lens.AsOf) - x5).TotalHours) : null, taskKeys);
    }
}
