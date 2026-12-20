namespace ShipLean.Application.Features.Rituals.Scheduling;

// What one scheduler pass did: how many due rituals it claimed and committed (a start, a missed record, or both), and how many it had to
// leave for the next pass.
public sealed record RitualTickResult(int Claimed, int Failed);
