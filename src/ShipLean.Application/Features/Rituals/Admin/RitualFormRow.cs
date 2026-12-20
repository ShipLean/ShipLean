namespace ShipLean.Application.Features.Rituals.Admin;

internal sealed record RitualFormRow(Guid Id, string Name, string Prompt, string Cron, Guid? ConnectionId, bool Enabled);
