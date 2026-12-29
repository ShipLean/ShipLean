using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Automations;

// One change of an existing item's state. RunId: the run this write belongs to (WriteOptions.AutomationRunId), null for every
// other write.
public sealed record StateMove(
    Guid WorkItemId,
    string Key,
    Guid ProjectId,
    WorkItemTypeId Type,
    Guid FromStateId,
    Guid ToStateId,
    Guid? ActorId,
    StateMoveSource Source,
    Guid? RunId,
    DateTimeOffset At);
