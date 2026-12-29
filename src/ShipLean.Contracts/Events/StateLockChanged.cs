namespace ShipLean.Contracts.Events;

// An item's state lock started, changed its phase or ended: boards, lists and item pages refetch.
public sealed record StateLockChanged(Guid ProjectId, Guid WorkItemId, bool Locked) : ProjectEvent(ProjectId);
