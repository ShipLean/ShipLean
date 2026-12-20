namespace ShipLean.Contracts.Rituals;

// The saved values of a ritual in the form. ConnectionId is null for the project's connection.
public sealed record RitualFormValuesDto(Guid Id, string Name, string Prompt, RitualSchedule Schedule, Guid? ConnectionId, bool Enabled);
