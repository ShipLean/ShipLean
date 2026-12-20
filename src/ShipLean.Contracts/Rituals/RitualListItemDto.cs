namespace ShipLean.Contracts.Rituals;

// One row of the list. NextDue* are null while the ritual is off; LastRun is null before the first run.
public sealed record RitualListItemDto(
    Guid Id,
    string Name,
    string ScheduleText,
    bool Enabled,
    DateTimeOffset? NextDueAt,
    string? NextDueLabel,
    string? NextDueUtcLabel,
    RitualLastRunDto? LastRun);
