namespace ShipLean.Contracts.Views.Timeline;

// Where an execution's time went; the four add up to it. Building: at least one started task was open; an approved one left in
// Active counts up to its approval or last commit. WaitingForMerge: no task was, up to a linked pull request's merge. BetweenTasks:
// no task was and nothing merged, with more work to come. LeftOpen: all the work was done (and merged, when a merge is known) and
// the Feature was still not closed.
public sealed record TimelineSplitDto(
    TimelineSpanDto Building,
    TimelineSpanDto WaitingForMerge,
    TimelineSpanDto BetweenTasks,
    TimelineSpanDto LeftOpen);
