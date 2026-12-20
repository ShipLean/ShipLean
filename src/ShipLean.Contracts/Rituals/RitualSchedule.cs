namespace ShipLean.Contracts.Rituals;

// What the picker holds. Time ("HH:mm") is in the person's zone. Days: 0 Sunday to 6 Saturday. DayOfMonth: 1 to 27.
// EveryHours: 1, 2, 3, 4, 6, 8 or 12. Cron only for Custom, in UTC. Fields a kind doesn't use are null.
public sealed record RitualSchedule(RitualScheduleKind Kind, string? Time, IReadOnlyList<int>? Days, int? DayOfMonth, int? EveryHours, string? Cron);
