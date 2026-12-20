using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Admin;

// A body that passed validation: the schedule's cron and its coming times at the moment it was checked.
internal sealed record ValidRitualBody(string Name, string Prompt, RitualSchedule Schedule, Guid? ConnectionId, bool Enabled, RitualSchedulePreview Preview);
