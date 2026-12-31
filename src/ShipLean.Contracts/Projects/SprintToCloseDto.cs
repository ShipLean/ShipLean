using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Sprints;

namespace ShipLean.Contracts.Projects;

// A sprint that has to be closed before sprints can be turned off: started, not decided, and either still running by its
// dates or holding unfinished items. Status is Current or Past.
public sealed record SprintToCloseDto(Guid Id, string Name, SprintStatus Status, RolloverStatus? RolloverStatus);
