using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Runs;

// A run to start. ScheduledFor is the occurrence, null for Run now; StartedBy is the admin who pressed Run now, null for a scheduled run.
public sealed record RitualRunRequest(Guid RitualId, RitualRunTrigger Trigger, DateTimeOffset? ScheduledFor, Guid? StartedBy);
