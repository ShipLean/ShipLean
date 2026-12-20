namespace ShipLean.Contracts.Rituals;

// What the schedule picker offers. Custom takes a cron in UTC; the others take a time in the person's zone.
public enum RitualScheduleKind
{
    EveryDay,
    DaysOfWeek,
    Monthly,
    EveryHours,
    Custom,
}
