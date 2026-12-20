namespace ShipLean.Contracts.Events;

// A ritual, one of its runs or a run's session changed: an open Rituals page refetches. Published after the commit of every write to them.
public sealed record RitualChanged(Guid ProjectId, Guid RitualId) : ProjectEvent(ProjectId);
