namespace ShipLean.Contracts.Rituals;

// Who scheduled runs act as. IsMember is false once the person left the project: scheduled runs are blocked.
public sealed record RitualRunsAsDto(Guid Id, string Name, bool IsMember, string SavedLabel);
