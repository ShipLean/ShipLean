namespace ShipLean.Contracts.Rituals;

// Cron and Text are null exactly when Error is set.
public sealed record RitualSchedulePreviewDto(string? Error, string? Cron, string? Text, IReadOnlyList<RitualNextRunDto> NextRuns);
