namespace ShipLean.Contracts.Rituals;

// One run in the list. Unseen: a failed, stale or blocked run an admin has not opened.
public sealed record RitualRunDto(
    Guid Id,
    RitualRunState State,
    RitualRunReasonDto? Reason,
    string DueLabel,
    string Text,
    RitualRunTriggerDto Trigger,
    string StartedByLabel,
    string? TookLabel,
    bool Unseen);
