namespace ShipLean.Application.Features.Rituals.Runs;

// Times that passed while ShipLean was down: the newest of them, how many there were and the late-start limit that applied.
public sealed record RitualMissedRuns(Guid RitualId, DateTimeOffset NewestScheduledFor, int Count, TimeSpan LateLimit);
