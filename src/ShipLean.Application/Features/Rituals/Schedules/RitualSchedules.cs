using System.Globalization;
using System.Text.RegularExpressions;
using ShipLean.Application.Cron;
using ShipLean.Core;
using ShipLean.Contracts.Cron;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Schedules;

// Converts what the picker holds (a time in the person's zone) to one UTC cron and back (decisions D5, D11, D15): the offset of
// the zone at `now` is used, daylight saving is not looked at again. Moving to UTC can cross midnight, which moves the days.
public sealed partial class RitualSchedules(ICronSchedule cronSchedule) : IRitualSchedules
{
    public const string TimeError = "Enter a time from 00:00 to 23:59.";
    public const string DaysError = "Pick at least one day.";
    public const string DayOfMonthError = "Pick a day of the month from 1 to 27.";
    public const string EveryHoursError = "Pick every 1, 2, 3, 4, 6, 8 or 12 hours.";

    private const int MINUTES_PER_DAY = 24 * 60;
    private static readonly int[] AllowedEveryHours = [1, 2, 3, 4, 6, 8, 12];
    private static readonly string[] DayNames = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
    private static readonly string[] PluralDays = ["Sundays", "Mondays", "Tuesdays", "Wednesdays", "Thursdays", "Fridays", "Saturdays"];

    [GeneratedRegex(@"^([01]?\d|2[0-3]):([0-5]\d)$")]
    private static partial Regex TimePattern();

    public RitualSchedulePreview Preview(RitualSchedule schedule, DateTimeOffset now, TimeZoneInfo zone)
    {
        var (cron, error) = ToCron(schedule, Offset(now, zone));
        if (cron is null)
        {
            return Failed(error ?? TimeError);
        }
        var check = cronSchedule.Preview(cron, now);
        if (!check.Valid)
        {
            return Failed(check.Error ?? CronErrorFallback);
        }
        var text = schedule.Kind == RitualScheduleKind.Custom ? Describe(cron, now, zone) : Words(Normalised(schedule), cron, now, zone);
        return new RitualSchedulePreview(null, cron, text, [.. check.NextRuns.Take(5).Select(run => run.ToUniversalTime())]);
    }

    public RitualSchedule Read(string cron, DateTimeOffset now, TimeZoneInfo zone)
    {
        var fields = Fields(cron);
        return fields.Length == 0 ? Custom(cron) : ReadFields(fields, Offset(now, zone)) ?? Custom(string.Join(' ', fields));
    }

    public string Describe(string cron, DateTimeOffset now, TimeZoneInfo zone)
    {
        var schedule = Read(cron, now, zone);
        return schedule.Kind == RitualScheduleKind.Custom ? CustomWords(schedule.Cron ?? cron, Offset(now, zone)) : Words(schedule, cron, now, zone);
    }

    private const string CronErrorFallback = "Check the schedule.";

    private static RitualSchedulePreview Failed(string error) => new(error, null, null, []);

    private static int Offset(DateTimeOffset now, TimeZoneInfo zone) => (int)DisplayDate.OffsetAt(now, zone).TotalMinutes;

    private static RitualSchedule Custom(string? cron) => new(RitualScheduleKind.Custom, null, null, null, null, cron);

    // ---- picker to cron ----

    private static (string? Cron, string? Error) ToCron(RitualSchedule schedule, int offset)
    {
        if (schedule.Kind == RitualScheduleKind.Custom)
        {
            var fields = Fields(schedule.Cron);
            return fields.Length == 0 ? (null, CronSchedule.WrongFieldsError) : (string.Join(' ', fields), null);
        }
        if (!Enum.IsDefined(schedule.Kind))
        {
            return (null, TimeError);
        }
        if (!TryTime(schedule.Time, out var local))
        {
            return (null, TimeError);
        }
        var utc = local - offset;
        var shift = (int)Math.Floor(utc / (double)MINUTES_PER_DAY);
        utc -= shift * MINUTES_PER_DAY;
        var (minute, hour) = (utc % 60, utc / 60);
        return schedule.Kind switch
        {
            RitualScheduleKind.EveryDay => ($"{minute} {hour} * * *", null),
            RitualScheduleKind.DaysOfWeek => DaysCron(schedule.Days, minute, hour, shift),
            RitualScheduleKind.Monthly => MonthlyCron(schedule.DayOfMonth, minute, hour, shift),
            _ => HoursCron(schedule.EveryHours, minute, utc),
        };
    }

    private static (string? Cron, string? Error) DaysCron(IReadOnlyList<int>? days, int minute, int hour, int shift)
    {
        if (days is not { Count: > 0 } || days.Any(day => day is < 0 or > 6))
        {
            return (null, DaysError);
        }
        var utcDays = days.Select(day => Mod(day + shift, 7)).Distinct().Order().ToArray();
        var field = utcDays.Length == 7 ? "*" : DaysField(utcDays);
        return ($"{minute} {hour} * * {field}", null);
    }

    // Days that are one unbroken run of three or more read as a range ("0-4"), any other set as a list ("1,3,5").
    private static string DaysField(int[] days)
        => days.Length >= 3 && days[^1] - days[0] == days.Length - 1 ? $"{days[0]}-{days[^1]}" : string.Join(',', days);

    private static (string? Cron, string? Error) MonthlyCron(int? day, int minute, int hour, int shift)
    {
        if (day is not (>= 1 and <= 27))
        {
            return (null, DayOfMonthError);
        }
        var utcDay = day.Value + shift;
        return ($"{minute} {hour} {(utcDay < 1 ? "L" : utcDay.ToString(CultureInfo.InvariantCulture))} * *", null);
    }

    private static (string? Cron, string? Error) HoursCron(int? every, int minute, int utcMinuteOfDay)
    {
        if (every is not { } n || !AllowedEveryHours.Contains(n))
        {
            return (null, EveryHoursError);
        }
        if (n == 1)
        {
            return ($"{minute} * * * *", null);
        }
        var hours = Enumerable.Range(0, 24 / n).Select(i => (utcMinuteOfDay / 60 + i * n) % 24).Order();
        return ($"{minute} {string.Join(',', hours)} * * *", null);
    }

    private static bool TryTime(string? time, out int minutes)
    {
        minutes = 0;
        if (time is null || TimePattern().Match(time) is not { Success: true } match)
        {
            return false;
        }
        minutes = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * 60 + int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        return true;
    }

    private static RitualSchedule Normalised(RitualSchedule schedule)
    {
        TryTime(schedule.Time, out var minutes);
        return schedule with
        {
            Time = Clock(minutes),
            Days = schedule.Days?.Distinct().Order().ToArray(),
        };
    }

    // ---- cron to picker ----

    private static string[] Fields(string? cron)
    {
        var fields = (cron ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return fields.Length == 5 ? fields : [];
    }

    private static RitualSchedule? ReadFields(string[] fields, int offset)
    {
        var (minuteField, hourField, domField, monthField, dowField) = (fields[0], fields[1], fields[2], fields[3], fields[4]);
        if (monthField != "*" || !TryNumber(minuteField, 59, out var minute))
        {
            return null;
        }
        if (domField == "*" && dowField == "*")
        {
            return ReadDaily(hourField, minute, offset);
        }
        if (!TryNumber(hourField, 23, out var hour))
        {
            return null;
        }
        var local = hour * 60 + minute + offset;
        var shift = (int)Math.Floor(local / (double)MINUTES_PER_DAY);
        var time = Clock(Mod(local, MINUTES_PER_DAY));
        if (domField == "*")
        {
            return ReadDays(dowField, shift, time);
        }
        return dowField == "*" ? ReadMonthly(domField, shift, time) : null;
    }

    private static RitualSchedule? ReadDaily(string hourField, int minute, int offset)
    {
        if (hourField == "*")
        {
            return new RitualSchedule(RitualScheduleKind.EveryHours, Clock(Mod(minute + offset, 60)), null, null, 1, null);
        }
        if (TryNumber(hourField, 23, out var single))
        {
            return new RitualSchedule(RitualScheduleKind.EveryDay, Clock(Mod(single * 60 + minute + offset, MINUTES_PER_DAY)), null, null, null, null);
        }
        var hours = ParseList(hourField, 23);
        if (hours.Length < 2)
        {
            return null;
        }
        var step = hours[1] - hours[0];
        var fits = 24 % step == 0 && hours[0] < step && hours.Length == 24 / step && hours.Select((hour, i) => hour == hours[0] + i * step).All(ok => ok);
        if (!fits || !AllowedEveryHours.Contains(step))
        {
            return null;
        }
        var start = hours.Select(hour => Mod(hour * 60 + minute + offset, MINUTES_PER_DAY)).Min();
        return new RitualSchedule(RitualScheduleKind.EveryHours, Clock(start), null, null, step, null);
    }

    private static RitualSchedule? ReadDays(string dowField, int shift, string time)
    {
        var days = ParseList(dowField, 7);
        if (days.Length == 0)
        {
            return null;
        }
        var local = days.Select(day => Mod(day % 7 + shift, 7)).Distinct().Order().ToArray();
        return new RitualSchedule(local.Length == 7 ? RitualScheduleKind.EveryDay : RitualScheduleKind.DaysOfWeek, time, local.Length == 7 ? null : local, null, null, null);
    }

    private static RitualSchedule? ReadMonthly(string domField, int shift, string time)
    {
        var local = LocalDayOfMonth(domField, shift);
        return local is >= 1 and <= 27 ? new RitualSchedule(RitualScheduleKind.Monthly, time, null, local, null, null) : null;
    }

    // The last day of a month is a different date in each month, so only a move to the next day gives the 1st.
    private static int LocalDayOfMonth(string domField, int shift)
    {
        if (domField == "L")
        {
            return shift == 1 ? 1 : -1;
        }
        return TryNumber(domField, 31, out var number) && number >= 1 ? number + shift : -1;
    }

    // A number, or a list and ranges of numbers ("1,3,5", "0-4"), as sorted distinct values; none when it is anything else.
    private static int[] ParseList(string field, int max)
    {
        var values = new SortedSet<int>();
        foreach (var part in field.Split(','))
        {
            var ends = part.Split('-');
            if (ends.Length > 2 || !TryNumber(ends[0], max, out var from) || !TryNumber(ends[^1], max, out var to) || to < from)
            {
                return [];
            }
            values.UnionWith(Enumerable.Range(from, to - from + 1));
        }
        return [.. values];
    }

    private static bool TryNumber(string field, int max, out int value)
        => int.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= max;

    // ---- words ----

    private string Words(RitualSchedule schedule, string cron, DateTimeOffset now, TimeZoneInfo zone)
    {
        var at = schedule.Time ?? "00:00";
        return schedule.Kind switch
        {
            RitualScheduleKind.EveryDay => $"Every day at {at}",
            RitualScheduleKind.DaysOfWeek => $"{DaysWords(schedule.Days ?? [])} at {at}",
            RitualScheduleKind.Monthly => $"Day {schedule.DayOfMonth} of every month at {at}",
            RitualScheduleKind.EveryHours => EveryHoursWords(schedule.EveryHours ?? 1, at),
            _ => Describe(cron, now, zone),
        };
    }

    private static string DaysWords(IReadOnlyList<int> days)
    {
        var ordered = days.Distinct().OrderBy(day => Mod(day - 1, 7)).ToArray();
        return ordered switch
        {
            [1, 2, 3, 4, 5] => "Weekdays",
            { Length: 7 } => "Every day",
            [var only] => PluralDays[only],
            _ => string.Join(", ", ordered.Select(day => DayNames[day])),
        };
    }

    private static string EveryHoursWords(int every, string at)
    {
        if (every != 1)
        {
            return $"Every {every} hours, starting at {at}";
        }
        var minute = int.Parse(at[3..], CultureInfo.InvariantCulture);
        return minute == 0 ? "Every hour, on the hour" : $"Every hour, at {minute} minutes past";
    }

    // Day 28 and later, or the last day: shown in UTC, because no zone reads them as a day the picker holds.
    private static string CustomWords(string cron, int offset)
    {
        var fields = Fields(cron);
        if (fields.Length == 0 || fields[3] != "*" || fields[4] != "*" || !TryNumber(fields[0], 59, out var minute) || !TryNumber(fields[1], 23, out var hour))
        {
            return "Custom schedule";
        }
        string? day = null;
        if (fields[2] == "L")
        {
            day = "The last day of every month";
        }
        else if (TryNumber(fields[2], 31, out var number) && number >= 1)
        {
            day = $"Day {number} of every month";
        }
        if (day is null)
        {
            return "Custom schedule";
        }
        var zoneNote = offset == 0 ? "" : " UTC";
        return $"{day} at {Clock(hour * 60 + minute)}{zoneNote}";
    }

    private static string Clock(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";

    private static int Mod(int value, int by) => ((value % by) + by) % by;
}
