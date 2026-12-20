namespace ShipLean.Application.Features.Rituals.Scheduling;

// What one scheduler pass did: how many due rituals it claimed and committed, and how many it had to leave for the next pass.
public sealed record RitualTickResult(int Started, int Failed);
