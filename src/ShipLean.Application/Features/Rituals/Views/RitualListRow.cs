namespace ShipLean.Application.Features.Rituals.Views;

// One ritual of the list. Its newest run comes beside it, as a RitualRunRow that is null for a ritual that never ran.
internal sealed record RitualListRow(Guid RitualId, string Name, string Cron, bool Enabled, DateTimeOffset? NextDueAt);
