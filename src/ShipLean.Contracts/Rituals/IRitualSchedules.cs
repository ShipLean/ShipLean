namespace ShipLean.Contracts.Rituals;

// Converts between the picker and the stored UTC cron. The only place a picker value becomes a cron.
public interface IRitualSchedules
{
    // Never throws on bad input: the error is in the answer.
    RitualSchedulePreview Preview(RitualSchedule schedule, DateTimeOffset now, TimeZoneInfo zone);

    // The picker for a stored cron; Custom when it fits no kind in the reader's zone.
    RitualSchedule Read(string cron, DateTimeOffset now, TimeZoneInfo zone);

    // "Weekdays at 02:00".
    string Describe(string cron, DateTimeOffset now, TimeZoneInfo zone);
}
