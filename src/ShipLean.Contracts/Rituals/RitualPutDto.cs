namespace ShipLean.Contracts.Rituals;

// The body of create and edit. ConnectionId null: the project's connection.
public sealed record RitualPutDto(string Name, string Prompt, RitualSchedule Schedule, Guid? ConnectionId, bool Enabled);
