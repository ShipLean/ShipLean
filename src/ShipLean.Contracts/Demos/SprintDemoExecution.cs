using ShipLean.Contracts.Views.Timeline;

namespace ShipLean.Contracts.Demos;

// The timeline's execution: from the first task going Active to the Feature's finish. End is null while the Feature is open.
// Split is where the time went: building, waiting for merge, between tasks and left open after the work was done.
public sealed record SprintDemoExecution(DateTimeOffset? Start, DateTimeOffset? End, double? CalendarDays, TimelineSplitDto? Split = null);
