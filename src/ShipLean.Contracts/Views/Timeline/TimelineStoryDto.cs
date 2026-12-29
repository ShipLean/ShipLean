using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Views.Timeline;

// A story's or bug's bracket (D3): from its first task going Active to its last task going Resolved. Type is Story or Bug.
// A task closed without ever being started counts only up to its last commit, and not at all without one. End is null while a started
// task is open, or while the story is open with a task not started; Hours then runs to AsOf. Tasks are its task keys in bar order.
public sealed record TimelineStoryDto(
    string Key,
    WorkItemTypeId Type,
    string Title,
    TimelinePersonDto? Assignee,
    DateTimeOffset? Start,
    DateTimeOffset? End,
    double? StartHours,
    double? EndHours,
    double? Hours,
    string? StartLabel,
    string? EndLabel,
    string? DurationLabel,
    IReadOnlyList<string> Tasks);
