namespace ShipLean.Contracts.Rituals;

// The newest run of a ritual, on the list.
public sealed record RitualLastRunDto(Guid Id, RitualRunState State, string Text, string AtLabel);
