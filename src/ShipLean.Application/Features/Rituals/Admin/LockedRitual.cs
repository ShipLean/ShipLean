namespace ShipLean.Application.Features.Rituals.Admin;

// A ritual's row as read under its lock, with the database clock at that moment.
internal sealed record LockedRitual(string Cron, bool Enabled, DateTimeOffset? NextDueAt, DateTimeOffset Now);
