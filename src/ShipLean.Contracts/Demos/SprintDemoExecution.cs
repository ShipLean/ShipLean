using ShipLean.Contracts.Views.Timeline;

namespace ShipLean.Contracts.Demos;

// The timeline's build time: from the first task going Active to the last work done, not to the day the Feature was closed.
// BuiltEnd, BuiltHours and BuiltLabel are null while the Feature is open.
// Split is where the time went: building, waiting for merge, between tasks and left open after the work was done.
public sealed record SprintDemoExecution(DateTimeOffset? Start, DateTimeOffset? BuiltEnd, double? BuiltHours, string? BuiltLabel, TimelineSplitDto? Split = null);
