namespace ShipLean.Application.Features.Rituals.Admin;

// What the locking statement returns; LockedRitual adds the clock read after it.
internal sealed record RitualRowLock(string Cron, bool Enabled, DateTimeOffset? NextDueAt);
