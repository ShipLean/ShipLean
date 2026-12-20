using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Cron;
using ShipLean.Application.Features.Rituals.Schedules;
using ShipLean.Contracts.Rituals;

namespace ShipLean.UnitTest.Rituals;

// A time picked in the person's zone becomes one UTC cron, and a stored cron reads back as the same picker and words (C2).
// Every expected cron is written out by hand.
[TestFixture]
public class RitualSchedulesTests
{
    // A Sunday in winter: New York is UTC-5, Bangkok UTC+7, Kolkata UTC+5:30.
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static readonly TimeZoneInfo Bangkok = TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok");
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly TimeZoneInfo Kolkata = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    private static RitualSchedules Schedules() => new(new CronSchedule(new FakeTimeProvider(Now)));

    private static RitualSchedule EveryDay(string time) => new(RitualScheduleKind.EveryDay, time, null, null, null, null);
    private static RitualSchedule Days(string time, params int[] days) => new(RitualScheduleKind.DaysOfWeek, time, days, null, null, null);
    private static RitualSchedule Monthly(string time, int day) => new(RitualScheduleKind.Monthly, time, null, day, null, null);
    private static RitualSchedule Hours(string time, int every) => new(RitualScheduleKind.EveryHours, time, null, null, every, null);
    private static RitualSchedule Custom(string? cron) => new(RitualScheduleKind.Custom, null, null, null, null, cron);

    private static TimeZoneInfo Zone(string name) => name switch
    {
        "Bangkok" => Bangkok,
        "New York" => NewYork,
        "Kolkata" => Kolkata,
        _ => Utc,
    };

    [TestCase("Bangkok", "0 19 * * *")]
    [TestCase("New York", "0 7 * * *")]
    [TestCase("Kolkata", "30 20 * * *")]
    [TestCase("UTC", "0 2 * * *")]
    public void Preview_WhenEveryDay_ShouldConvertToUtc(string zone, string cron)
    {
        var preview = Schedules().Preview(EveryDay("02:00"), Now, Zone(zone));

        preview.Error.ShouldBeNull();
        preview.Cron.ShouldBe(cron);
        preview.Text.ShouldBe("Every day at 02:00");
    }

    [TestCase("Bangkok", "0 1 * * 1,3,5")]
    [TestCase("New York", "0 13 * * 1,3,5")]
    [TestCase("Kolkata", "30 2 * * 1,3,5")]
    [TestCase("UTC", "0 8 * * 1,3,5")]
    public void Preview_WhenDaysOfWeek_ShouldConvertToUtc(string zone, string cron)
    {
        var preview = Schedules().Preview(Days("08:00", 1, 3, 5), Now, Zone(zone));

        preview.Cron.ShouldBe(cron);
        preview.Text.ShouldBe("Mon, Wed, Fri at 08:00");
    }

    [TestCase("Bangkok", "0 19 L * *")]
    [TestCase("New York", "0 7 1 * *")]
    [TestCase("Kolkata", "30 20 L * *")]
    [TestCase("UTC", "0 2 1 * *")]
    public void Preview_WhenMonthly_ShouldConvertToUtc(string zone, string cron)
    {
        var preview = Schedules().Preview(Monthly("02:00", 1), Now, Zone(zone));

        preview.Cron.ShouldBe(cron);
        preview.Text.ShouldBe("Day 1 of every month at 02:00");
    }

    [TestCase("Bangkok", "0 1,7,13,19 * * *")]
    [TestCase("New York", "0 1,7,13,19 * * *")]
    [TestCase("Kolkata", "30 2,8,14,20 * * *")]
    [TestCase("UTC", "0 2,8,14,20 * * *")]
    public void Preview_WhenEveryHours_ShouldListTheHoursRoundMidnight(string zone, string cron)
    {
        var preview = Schedules().Preview(Hours("02:00", 6), Now, Zone(zone));

        preview.Cron.ShouldBe(cron);
        preview.Text.ShouldBe("Every 6 hours, starting at 02:00");
    }

    [Test]
    public void Preview_WhenEveryTwoHoursInKolkata_ShouldKeepTheHalfHourMinute()
    {
        var preview = Schedules().Preview(Hours("00:00", 2), Now, Kolkata);

        preview.Cron.ShouldBe("30 0,2,4,6,8,10,12,14,16,18,20,22 * * *");
        preview.Text.ShouldBe("Every 2 hours, starting at 00:00");
    }

    [Test]
    public void Preview_WhenEveryHourOnTheHour_ShouldUseStar()
    {
        var preview = Schedules().Preview(Hours("00:00", 1), Now, Bangkok);

        preview.Cron.ShouldBe("0 * * * *");
        preview.Text.ShouldBe("Every hour, on the hour");
    }

    [Test]
    public void Preview_WhenEveryHourAtMinutes_ShouldKeepTheMinute()
    {
        var preview = Schedules().Preview(Hours("00:15", 1), Now, Kolkata);

        preview.Cron.ShouldBe("45 * * * *");
        preview.Text.ShouldBe("Every hour, at 15 minutes past");
    }

    [Test]
    public void Preview_WhenCustom_ShouldKeepTheCronAsTyped()
    {
        var preview = Schedules().Preview(Custom("30 6 * * 1"), Now, Bangkok);

        preview.Cron.ShouldBe("30 6 * * 1");
        preview.Error.ShouldBeNull();
        preview.NextRuns.Count.ShouldBe(5);
    }

    [Test]
    public void Preview_WhenWeekdaysInBangkok_ShouldShiftDaysBackAndReadBackAsWeekdays()
    {
        var schedules = Schedules();

        var preview = schedules.Preview(Days("02:00", 1, 2, 3, 4, 5), Now, Bangkok);

        preview.Cron.ShouldBe("0 19 * * 0-4");
        preview.Text.ShouldBe("Weekdays at 02:00");
        schedules.Read("0 19 * * 0-4", Now, Bangkok).ShouldBeEquivalentTo(Days("02:00", 1, 2, 3, 4, 5));
        schedules.Describe("0 19 * * 0-4", Now, Bangkok).ShouldBe("Weekdays at 02:00");
    }

    [Test]
    public void Preview_WhenWeekdaysInNewYorkLate_ShouldShiftDaysForward()
    {
        var preview = Schedules().Preview(Days("22:00", 1, 2, 3, 4, 5), Now, NewYork);

        preview.Cron.ShouldBe("0 3 * * 2-6");
    }

    [Test]
    public void Preview_WhenSundayInBangkok_ShouldWrapToSaturday()
    {
        var preview = Schedules().Preview(Days("02:00", 0), Now, Bangkok);

        preview.Cron.ShouldBe("0 19 * * 6");
        preview.Text.ShouldBe("Sundays at 02:00");
    }

    [Test]
    public void Preview_WhenSaturdayLateInNewYork_ShouldWrapToSunday()
    {
        var preview = Schedules().Preview(Days("22:00", 6), Now, NewYork);

        preview.Cron.ShouldBe("0 3 * * 0");
        preview.Text.ShouldBe("Saturdays at 22:00");
    }

    [Test]
    public void Preview_WhenMondayEarlyInBangkok_ShouldGiveMondaysText()
    {
        var preview = Schedules().Preview(Days("08:00", 1), Now, Bangkok);

        preview.Cron.ShouldBe("0 1 * * 1");
        preview.Text.ShouldBe("Mondays at 08:00");
    }

    [Test]
    public void Preview_WhenAllSevenDays_ShouldBeEveryDay()
    {
        var preview = Schedules().Preview(Days("08:00", 0, 1, 2, 3, 4, 5, 6), Now, Utc);

        preview.Cron.ShouldBe("0 8 * * *");
        preview.Text.ShouldBe("Every day at 08:00");
    }

    [Test]
    public void Preview_WhenDayOneInBangkok_ShouldBeTheLastDayOfTheMonthBefore()
    {
        var preview = Schedules().Preview(Monthly("02:00", 1), Now, Bangkok);

        preview.Cron.ShouldBe("0 19 L * *");
    }

    [Test]
    public void Preview_WhenDayTwentySevenInNewYorkLate_ShouldBeDayTwentyEight()
    {
        var preview = Schedules().Preview(Monthly("22:00", 27), Now, NewYork);

        preview.Cron.ShouldBe("0 3 28 * *");
    }

    [Test]
    public void Preview_WhenDayTwoInBangkok_ShouldBeDayOne()
    {
        var preview = Schedules().Preview(Monthly("02:00", 2), Now, Bangkok);

        preview.Cron.ShouldBe("0 19 1 * *");
    }

    [Test]
    public void Preview_WhenDayTwentySevenInBangkok_ShouldBeDayTwentySix()
    {
        var preview = Schedules().Preview(Monthly("02:00", 27), Now, Bangkok);

        preview.Cron.ShouldBe("0 19 26 * *");
    }

    [Test]
    public void Preview_WhenWeekdaysInBangkok_ShouldListFiveUtcRuns()
    {
        var preview = Schedules().Preview(Days("02:00", 1, 2, 3, 4, 5), Now, Bangkok);

        preview.NextRuns.ShouldBe([.. new[] { 20, 21, 22, 23, 24 }.Select(day => new DateTimeOffset(2026, 12, day, 19, 0, 0, TimeSpan.Zero))]);
    }

    [Test]
    public void Read_WhenDayOneInBangkok_ShouldBeMonthlyDayOne()
    {
        var schedule = Schedules().Read("0 19 L * *", Now, Bangkok);

        schedule.ShouldBeEquivalentTo(Monthly("02:00", 1));
    }

    [Test]
    public void Read_WhenLastDayInUtc_ShouldBeCustomWithTheStoredCron()
    {
        var schedules = Schedules();

        schedules.Read("0 19 L * *", Now, Utc).ShouldBeEquivalentTo(Custom("0 19 L * *"));
        schedules.Describe("0 19 L * *", Now, Utc).ShouldBe("The last day of every month at 19:00");
    }

    [Test]
    public void Read_WhenLastDayInNewYork_ShouldBeCustomAndSayUtc()
    {
        var schedules = Schedules();

        schedules.Read("0 19 L * *", Now, NewYork).ShouldBeEquivalentTo(Custom("0 19 L * *"));
        schedules.Describe("0 19 L * *", Now, NewYork).ShouldBe("The last day of every month at 19:00 UTC");
    }

    [Test]
    public void Describe_WhenDayTwentyEightInUtc_ShouldSayTheDay()
    {
        var schedules = Schedules();

        schedules.Read("0 19 28 * *", Now, Utc).ShouldBeEquivalentTo(Custom("0 19 28 * *"));
        schedules.Describe("0 19 28 * *", Now, Utc).ShouldBe("Day 28 of every month at 19:00");
    }

    [Test]
    public void Describe_WhenDayTwentyEightInBangkok_ShouldBeDayTwentySevenLocally()
    {
        var schedules = Schedules();

        schedules.Read("0 19 27 * *", Now, Bangkok).ShouldBeEquivalentTo(Monthly("02:00", 28).Kind == RitualScheduleKind.Monthly ? Custom("0 19 27 * *") : null);
        schedules.Describe("0 19 27 * *", Now, Bangkok).ShouldBe("Day 28 of every month at 02:00");
    }

    [Test]
    public void Read_WhenNothingFits_ShouldBeCustom()
    {
        var schedules = Schedules();

        schedules.Read("0 2 * 6 *", Now, Utc).ShouldBeEquivalentTo(Custom("0 2 * 6 *"));
        schedules.Read("*/10 * * * *", Now, Utc).ShouldBeEquivalentTo(Custom("*/10 * * * *"));
        schedules.Read("not a cron", Now, Utc).ShouldBeEquivalentTo(Custom("not a cron"));
        schedules.Describe("0 2 * 6 *", Now, Utc).ShouldBe("Custom schedule");
    }

    [Test]
    public void Read_WhenEveryHoursStartsAfterMidnight_ShouldStartAtTheFirstHourOfTheDay()
    {
        var schedule = Schedules().Read("0 1,7,13,19 * * *", Now, Bangkok);

        schedule.ShouldBeEquivalentTo(Hours("02:00", 6));
    }

    [Test]
    public void Custom_WhenRunsEveryThirtyMinutes_ShouldBeRefused()
    {
        var preview = Schedules().Preview(Custom("*/30 * * * *"), Now, Bangkok);

        preview.Error.ShouldBe("Runs must be at least 1 hour apart.");
        preview.Cron.ShouldBeNull();
        preview.Text.ShouldBeNull();
        preview.NextRuns.ShouldBeEmpty();
    }

    [Test]
    public void Preview_WhenCustomCronHasWrongFields_ShouldReturnCronScheduleMessage()
    {
        var preview = Schedules().Preview(Custom("0 2 * *"), Now, Utc);

        preview.Error.ShouldBe(CronSchedule.WrongFieldsError);
    }

    [TestCase("Bangkok", 0)]
    [TestCase("Bangkok", 5)]
    [TestCase("New York", 0)]
    [TestCase("New York", 22)]
    [TestCase("Kolkata", 3)]
    [TestCase("UTC", 23)]
    public void RoundTrip_WhenEveryKind_ShouldReadBackUnchanged(string zoneName, int hour)
    {
        var zone = Zone(zoneName);
        var schedules = Schedules();
        var time = $"{hour:00}:20";
        RitualSchedule[] pickers =
        [
            EveryDay(time),
            Days(time, 1, 3, 5),
            Days(time, 0, 6),
            Days(time, 1, 2, 3, 4, 5),
            Days(time, 2),
            Monthly(time, 1),
            Monthly(time, 14),
            Monthly(time, 27),
            Hours($"{hour % 2:00}:20", 2),
            Hours($"{hour % 6:00}:20", 6),
            Hours($"{hour % 12:00}:20", 12),
            Hours("00:20", 1),
            Hours("00:00", 1),
            Custom("15 3 * 2,8 4"),
        ];

        var failures = new List<string>();
        foreach (var picker in pickers)
        {
            var preview = schedules.Preview(picker, Now, zone);
            var back = preview.Cron is null ? null : schedules.Read(preview.Cron, Now, zone);
            if (preview.Error is not null || back is null || !Same(picker, back) || schedules.Describe(preview.Cron!, Now, zone) != preview.Text)
            {
                failures.Add($"{picker.Kind} {picker.Time} {string.Join(',', picker.Days ?? [])} {picker.DayOfMonth} {picker.EveryHours}: {preview.Error} {preview.Cron} {back?.Kind} {back?.Time}");
            }
        }

        failures.ShouldBeEmpty();
    }

    private static bool Same(RitualSchedule a, RitualSchedule b)
        => a.Kind == b.Kind && a.Time == b.Time && a.DayOfMonth == b.DayOfMonth && a.EveryHours == b.EveryHours && a.Cron == b.Cron
           && (a.Days ?? []).SequenceEqual(b.Days ?? []);

    [Test]
    public void Preview_WhenTimeIsBad_ShouldReturnTheTimeError()
    {
        var schedules = Schedules();
        string?[] bad = ["", null, "24:00", "12:60", "7", "ab:cd", "1:2", "12:5"];

        foreach (var time in bad)
        {
            var preview = schedules.Preview(EveryDay(time!), Now, Bangkok);
            preview.Error.ShouldBe("Enter a time from 00:00 to 23:59.", $"time '{time}'");
            preview.Cron.ShouldBeNull();
            preview.Text.ShouldBeNull();
            preview.NextRuns.ShouldBeEmpty();
        }
    }

    [Test]
    public void Preview_WhenNoDayIsPicked_ShouldAskForOne()
    {
        var schedules = Schedules();

        schedules.Preview(Days("02:00"), Now, Bangkok).Error.ShouldBe("Pick at least one day.");
        schedules.Preview(new RitualSchedule(RitualScheduleKind.DaysOfWeek, "02:00", null, null, null, null), Now, Bangkok).Error.ShouldBe("Pick at least one day.");
    }

    [Test]
    public void Preview_WhenDayOrCountIsOutOfRange_ShouldReturnAnErrorAndNotThrow()
    {
        var schedules = Schedules();
        RitualSchedule[] bad =
        [
            Days("02:00", 7),
            Days("02:00", -1),
            Monthly("02:00", 0),
            Monthly("02:00", 28),
            new(RitualScheduleKind.Monthly, "02:00", null, null, null, null),
            Hours("02:00", 5),
            Hours("02:00", 0),
            new(RitualScheduleKind.EveryHours, "02:00", null, null, null, null),
            Custom(null),
            Custom(""),
            Custom("0 25 * * *"),
            new((RitualScheduleKind)99, "02:00", null, null, null, null),
        ];

        foreach (var picker in bad)
        {
            var preview = schedules.Preview(picker, Now, Bangkok);
            preview.Error.ShouldNotBeNullOrEmpty($"{picker.Kind} {picker.Days?.FirstOrDefault()} {picker.DayOfMonth} {picker.EveryHours}");
            preview.Cron.ShouldBeNull();
            preview.NextRuns.ShouldBeEmpty();
        }
    }

    [Test]
    public void Preview_WhenTimeIsPaddedBadlyButValid_ShouldNormalise()
    {
        var preview = Schedules().Preview(EveryDay("2:05"), Now, Utc);

        preview.Cron.ShouldBe("5 2 * * *");
        preview.Text.ShouldBe("Every day at 02:05");
    }
}
