using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Persisted;

// From null means any state. A transition whose From or To is no longer a live state is Invalid (derived, never stored). Froms lists
// every From state: null in an older document (read it as [From], or as any state when From is null), [] means any state. A writer
// sends From as the first of Froms, or null.
public sealed record TransitionJson(string Id, WorkItemTypeId Type, StateRefJson? From, StateRefJson To, IReadOnlyList<ActionJson> Actions, IReadOnlyList<StateRefJson>? Froms = null);
