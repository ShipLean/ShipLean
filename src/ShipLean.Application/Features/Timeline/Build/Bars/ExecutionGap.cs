using ShipLean.Application.Features.Timeline.Facts;
using ShipLean.Contracts.Delays;

namespace ShipLean.Application.Features.Timeline.Build.Bars;

// A stretch of an execution when no task was open and there was more to do: waiting for merge (Merge is the pull request that ended
// it) or between tasks. TaskBefore is the task whose work ended last before it; TaskAfter the one whose work started when it ended,
// null when nobody has started the next one. Time left open after the work is not a gap.
public sealed record ExecutionGap(
    FeatureDelayKind Kind, DateTimeOffset From, DateTimeOffset To, TimelineMergeFact? Merge, string? TaskBefore, string? TaskAfter);
