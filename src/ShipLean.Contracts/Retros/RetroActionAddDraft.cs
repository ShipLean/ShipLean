namespace ShipLean.Contracts.Retros;

// Points of PointsProjectId to add to an action item. FixType is stored only when the item has no retro_action row yet.
public sealed record RetroActionAddDraft(Guid WorkItemId, Guid PointsProjectId, IReadOnlyList<Guid> PointIds, RetroFixType? FixType);
