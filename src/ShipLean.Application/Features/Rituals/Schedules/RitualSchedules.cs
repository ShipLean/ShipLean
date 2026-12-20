using ShipLean.Contracts.Cron;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Schedules;

// TODO: replaced by the schedule code, which converts the picker to one UTC cron and back.
public sealed class RitualSchedules(ICronSchedule cron) : IRitualSchedules
{
    public RitualSchedulePreview Preview(RitualSchedule schedule, DateTimeOffset now, TimeZoneInfo zone)
        => throw new NotImplementedException($"No route reaches the schedules yet ({cron.GetType().Name}).");

    public RitualSchedule Read(string cron, DateTimeOffset now, TimeZoneInfo zone)
        => throw new NotImplementedException($"No route reaches the schedules yet ({cron.GetType().Name}).");

    public string Describe(string cron, DateTimeOffset now, TimeZoneInfo zone)
        => throw new NotImplementedException($"No route reaches the schedules yet ({cron.GetType().Name}).");
}
