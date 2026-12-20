namespace ShipLean.Application.Features.Rituals.Admin;

// A ritual's row as read under its lock, with the database clock read once the lock was held.
internal sealed record LockedRitual(string Cron, bool Enabled, DateTimeOffset? NextDueAt, DateTimeOffset Now);
