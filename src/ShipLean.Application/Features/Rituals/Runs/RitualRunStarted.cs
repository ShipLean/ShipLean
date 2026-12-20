namespace ShipLean.Application.Features.Rituals.Runs;

public sealed record RitualRunStarted(
    Guid ProjectId, Guid RitualId, Guid RunId, RitualRunTrigger Trigger, RitualRunOutcome Outcome, RitualRunReason? Reason, Guid? SessionId);
