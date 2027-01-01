namespace ShipLean.Contracts.Views.Timeline;

// The execution the chart draws: from the first task going Active to the Feature's finish, or AsOf while it runs. Split says where that
// time went; null until something started. BuiltEnd, BuiltHours (one decimal) and BuiltLabel are the build time: from Start to the last work done, the
// later of the last finished task's end and the last linked merge (the finish, when there is neither). They are null while the Feature is open or when nothing started.
public sealed record TimelineExecutionDto(
    DateTimeOffset? Start, DateTimeOffset? End, double? CalendarDays, TimelineSplitDto? Split = null, DateTimeOffset? BuiltEnd = null, double? BuiltHours = null,
    string? BuiltLabel = null);
