namespace ShipLean.Contracts.Rituals;

// The domain answer for a picker value. Cron is null exactly when Error is set. NextRuns holds at most 5, in UTC.
// The wire shape is RitualSchedulePreviewDto, with labels.
public sealed record RitualSchedulePreview(string? Error, string? Cron, string? Text, IReadOnlyList<DateTimeOffset> NextRuns);
