namespace ShipLean.Contracts.Rituals;

// One coming run: the instant, its label in the viewer's zone and its label in UTC.
public sealed record RitualNextRunDto(DateTimeOffset At, string Label, string UtcLabel);
