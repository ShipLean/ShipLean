using ShipLean.Contracts.Rituals;

namespace ShipLean.TestSupport.Rituals;

// IRitualSchedules for a test: records every call and answers with what the test sets. The defaults: a valid preview of "0 19 * * 0-4",
// a Custom picker holding the cron it was given, and the cron itself as its description.
public sealed class FakeRitualSchedules : IRitualSchedules
{
    private readonly List<RitualFakeCall> _calls = [];

    public IReadOnlyList<RitualFakeCall> Calls => _calls;

    public Func<RitualSchedule, DateTimeOffset, TimeZoneInfo, RitualSchedulePreview> OnPreview { get; set; }
        = (_, _, _) => new RitualSchedulePreview(null, "0 19 * * 0-4", "Weekdays at 02:00", []);

    public Func<string, DateTimeOffset, TimeZoneInfo, RitualSchedule> OnRead { get; set; }
        = (cron, _, _) => new RitualSchedule(RitualScheduleKind.Custom, null, null, null, null, cron);

    public Func<string, DateTimeOffset, TimeZoneInfo, string> OnDescribe { get; set; } = (cron, _, _) => cron;

    public RitualSchedulePreview Preview(RitualSchedule schedule, DateTimeOffset now, TimeZoneInfo zone)
    {
        _calls.Add(new RitualFakeCall(nameof(Preview), [schedule, now, zone]));
        return OnPreview(schedule, now, zone);
    }

    public RitualSchedule Read(string cron, DateTimeOffset now, TimeZoneInfo zone)
    {
        _calls.Add(new RitualFakeCall(nameof(Read), [cron, now, zone]));
        return OnRead(cron, now, zone);
    }

    public string Describe(string cron, DateTimeOffset now, TimeZoneInfo zone)
    {
        _calls.Add(new RitualFakeCall(nameof(Describe), [cron, now, zone]));
        return OnDescribe(cron, now, zone);
    }
}
