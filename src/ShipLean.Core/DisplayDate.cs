using System.Globalization;

namespace ShipLean.Core;

// Pure, dependency-free logic lives in this project; ShipLean.Application, ShipLean.WebApi and the test projects
// reference it. The SPA never builds Date objects, so every date it shows is formatted here
// (.claude/skills/utc-everywhere): this is the last mile, where a UTC instant meets the viewer's time zone.
// Tests compute expected labels with the same functions and the run's clock (time is never frozen).
public static class DisplayDate
{
    public static string Format(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

    // "Last edited" style label: "just now", "12m ago", "2h ago"
    // (same calendar day), "Yesterday", "30 Sep" (this year), "2 Mar 2025" (an earlier year). Calendar days are
    // the viewer's zone; a value in the future (clock skew) reads "just now".
    public static string Relative(DateTimeOffset value, DateTimeOffset now, TimeZoneInfo zone)
    {
        var elapsed = now - value;
        var day = TimeZoneInfo.ConvertTime(value, zone);
        var today = TimeZoneInfo.ConvertTime(now, zone);
        if (elapsed < TimeSpan.FromMinutes(1))
        {
            return "just now";
        }
        if (elapsed < TimeSpan.FromHours(1))
        {
            return $"{(int)elapsed.TotalMinutes}m ago";
        }
        if (day.Date == today.Date)
        {
            return $"{(int)elapsed.TotalHours}h ago";
        }
        if (day.Date == today.Date.AddDays(-1))
        {
            return "Yesterday";
        }
        return ShortDay(value, now, zone);
    }

    // How long something has waited, for an Inbox row ("now", "14h", "4d", "3w"): whole units, always rounded down. Under an hour
    // (or a value in the future, clock skew) is "now"; then hours under a day, days under a week, and weeks after that.
    public static string Age(DateTimeOffset at, DateTimeOffset now)
    {
        var elapsed = now - at;
        if (elapsed < TimeSpan.FromHours(1))
        {
            return "now";
        }
        if (elapsed < TimeSpan.FromDays(1))
        {
            return $"{(int)elapsed.TotalHours}h";
        }
        if (elapsed < TimeSpan.FromDays(7))
        {
            return $"{(int)elapsed.TotalDays}d";
        }
        return $"{(int)(elapsed.TotalDays / 7)}w";
    }

    // Today's calendar day in the viewer's zone: the "not in the past" / "not after today" bound for an entered day.
    public static DateOnly Today(DateTimeOffset now, TimeZoneInfo zone) => DayOf(now, zone);

    // The calendar day an instant falls on in the viewer's zone (a date input's value, "yyyy-MM-dd").
    public static DateOnly DayOf(DateTimeOffset value, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(value, zone).DateTime);

    // Whole calendar days from today to the day value falls on, both in the viewer's zone ("due in 3 days").
    public static int DaysUntil(DateTimeOffset value, DateTimeOffset now, TimeZoneInfo zone) =>
        DayOf(value, zone).DayNumber - Today(now, zone).DayNumber;

    // The inbound edge's conversion of an entered day to the UTC instant it starts at in the viewer's zone. Some zones
    // change clocks at midnight, so midnight can be skipped (a gap: the day starts at the transition, read with the
    // offset in force before it) or happen twice (an overlap: the day starts at the first midnight, the larger offset).
    public static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        var offset = zone.GetUtcOffset(midnight);
        if (zone.IsInvalidTime(midnight))
        {
            offset = zone.GetUtcOffset(midnight.AddTicks(-1));
        }
        else if (zone.IsAmbiguousTime(midnight))
        {
            offset = zone.GetAmbiguousTimeOffsets(midnight).Max();
        }

        return new DateTimeOffset(midnight, offset).ToUniversalTime();
    }

    // The inbound edge's conversion of an entered day and time of day to the UTC instant it is in the viewer's zone. A time skipped by a
    // clock change reads with the offset in force before it; a time that happens twice is the first of the two (the larger offset).
    public static DateTimeOffset FromLocal(DateOnly day, TimeOnly time, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(time);
        var offset = zone.GetUtcOffset(local);
        if (zone.IsInvalidTime(local))
        {
            offset = zone.GetUtcOffset(local.AddDays(-1));
        }
        else if (zone.IsAmbiguousTime(local))
        {
            offset = zone.GetAmbiguousTimeOffsets(local).Max();
        }

        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    // A calendar date with its weekday ("Thu 25 Dec"), for a holiday on a sprint's capacity screen.
    public static string WeekdayDay(DateOnly day) => day.ToString("ddd d MMM", CultureInfo.InvariantCulture);

    // A calendar date without its weekday ("5 Oct"), for the timeline's week axis.
    public static string DayMonth(DateOnly day) => day.ToString("d MMM", CultureInfo.InvariantCulture);

    // A sprint's dates ("20 Oct – 2 Nov"); calendar days with no zone (D8). The year is added to both ends when either is not today's year.
    public static string SprintDates(DateOnly start, DateOnly end, DateOnly today)
    {
        var format = start.Year == today.Year && end.Year == today.Year ? "d MMM" : "d MMM yyyy";
        return $"{start.ToString(format, CultureInfo.InvariantCulture)} – {end.ToString(format, CultureInfo.InvariantCulture)}";
    }

    // A calendar day as the UI prints it ("Cleared · JD, 19 Oct"): "19 Oct" this year, "2 Mar 2025" otherwise.
    public static string ShortDay(DateTimeOffset value, DateTimeOffset now, TimeZoneInfo zone)
    {
        var day = TimeZoneInfo.ConvertTime(value, zone);
        var format = day.Year == TimeZoneInfo.ConvertTime(now, zone).Year ? "d MMM" : "d MMM yyyy";
        return day.ToString(format, CultureInfo.InvariantCulture);
    }

    // The Monday-to-Sunday week an instant falls in, in the viewer's zone, as a heading: "19–25 Oct", "30 Nov – 6 Dec", the
    // year added when the week's end is not in today's year ("30 Dec 2025 – 5 Jan 2026"), and prefixed "This week · " for
    // the week that holds now.
    public static string WeekLabel(DateTimeOffset value, DateTimeOffset now, TimeZoneInfo zone)
    {
        var first = WeekStart(DayOf(value, zone));
        var last = first.AddDays(6);
        var withYear = first.Year != Today(now, zone).Year || last.Year != Today(now, zone).Year;
        var dayFormat = withYear ? "d MMM yyyy" : "d MMM";
        var range = $"{first.ToString(dayFormat, CultureInfo.InvariantCulture)} – {last.ToString(dayFormat, CultureInfo.InvariantCulture)}";
        if (first.Month == last.Month && first.Year == last.Year)
        {
            var monthFormat = withYear ? "MMM yyyy" : "MMM";
            range = $"{first.Day}–{last.Day} {last.ToString(monthFormat, CultureInfo.InvariantCulture)}";
        }

        return WeekStart(Today(now, zone)) == first ? $"This week · {range}" : range;
    }

    private static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    // An instant as a day label in the viewer's zone ("Mon 5 Oct"), for the timeline's days and key dates.
    public static string DayLabel(DateTimeOffset value, TimeZoneInfo zone) => WeekdayDay(DayOf(value, zone));

    // An instant as a day with its year in the viewer's zone ("Mon 5 Oct 2026"), for headers that stand alone.
    public static string DayYear(DateTimeOffset value, TimeZoneInfo zone) => $"{DayLabel(value, zone)} {DayOf(value, zone).Year}";

    // An instant as a day and time in the viewer's zone ("Mon 5 Oct, 09:10"), for the timeline's starts, ends and periods.
    public static string DayTime(DateTimeOffset value, TimeZoneInfo zone) =>
        $"{DayLabel(value, zone)}, {TimeZoneInfo.ConvertTime(value, zone).ToString("HH:mm", CultureInfo.InvariantCulture)}";

    // The time of day in the viewer's zone ("07:02"), for lines such as "the version from 07:02".
    public static string Time(DateTimeOffset value, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(value, zone).ToString("HH:mm", CultureInfo.InvariantCulture);

    // The time of day with seconds in the viewer's zone ("07:02:05"), for log lines such as an import's.
    public static string LogTime(DateTimeOffset value, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(value, zone).ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    // The weekday in the viewer's zone ("Mon"), for lines such as "since Mon 09:12".
    public static string ShortWeekday(DateTimeOffset value, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(value, zone).ToString("ddd", CultureInfo.InvariantCulture);

    // A day and time in the viewer's zone, relative to today there: "today at 07:02", "yesterday at 07:02",
    // "tomorrow at 07:02", else the short day ("2 Mar at 07:02", "2 Mar 2025 at 07:02").
    public static string DayAt(DateTimeOffset value, DateTimeOffset now, TimeZoneInfo zone)
    {
        var days = DaysUntil(value, now, zone);
        var day = days switch
        {
            0 => "today",
            -1 => "yesterday",
            1 => "tomorrow",
            _ => ShortDay(value, now, zone),
        };
        return $"{day} at {Time(value, zone)}";
    }

    // The offset a save converts with: the zone's offset at that moment, daylight saving included. Rituals store UTC, so the
    // offset in force when a schedule is saved is the one its UTC time keeps.
    public static TimeSpan OffsetAt(DateTimeOffset now, TimeZoneInfo zone) => zone.GetUtcOffset(now);

    // The city of an IANA zone ("Bangkok", "America/New_York" reads "New York"), for "Times are in Bangkok time"; UTC reads "UTC".
    public static string ZoneCity(TimeZoneInfo zone)
    {
        var id = zone.Id;
        return id.Contains('/', StringComparison.Ordinal)
            ? id[(id.LastIndexOf('/') + 1)..].Replace('_', ' ')
            : id.Replace('_', ' ');
    }

    // A moment as weekday, day, month and time in the viewer's zone, without a comma ("Mon 21 Dec 02:00").
    public static string DayClock(DateTimeOffset value, TimeZoneInfo zone) =>
        $"{WeekdayDay(DayOf(value, zone))} {Time(value, zone)}";

    // A coming moment: "Today 12:00" on the viewer's day, else DayClock ("Mon 21 Dec 02:00").
    public static string NextClock(DateTimeOffset value, DateTimeOffset now, TimeZoneInfo zone) =>
        DaysUntil(value, now, zone) == 0 ? $"Today {Time(value, zone)}" : DayClock(value, zone);

    // A moment that has passed: "Today 10:00", the weekday and time ("Fri 02:00") within the last 6 days, else DayClock.
    public static string LastClock(DateTimeOffset value, DateTimeOffset now, TimeZoneInfo zone)
    {
        var days = DaysUntil(value, now, zone);
        return days switch
        {
            0 => $"Today {Time(value, zone)}",
            < 0 and >= -6 => $"{ShortWeekday(value, zone)} {Time(value, zone)}",
            _ => DayClock(value, zone),
        };
    }

    // A moment in UTC, shown beside the viewer's own time: "05:00 UTC" when it falls on the same date in both, else with its
    // UTC weekday ("Sun 19:00 UTC"), so a schedule that crosses a date line is not mistaken for the local one.
    public static string UtcClock(DateTimeOffset value, TimeZoneInfo zone)
    {
        var utc = value.ToUniversalTime();
        var time = utc.ToString("HH:mm", CultureInfo.InvariantCulture);
        return DayOf(value, zone) == DateOnly.FromDateTime(utc.DateTime)
            ? $"{time} UTC"
            : $"{utc.ToString("ddd", CultureInfo.InvariantCulture)} {time} UTC";
    }

    // A moment in UTC with its date ("20 Dec 19:00 UTC"), for what the server stores.
    public static string UtcDayClock(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("d MMM HH:mm", CultureInfo.InvariantCulture) + " UTC";

    // How long a run took, in whole minutes rounded down: "under 1 min", "14 min", "2 h 5 min", "2 h".
    public static string Took(TimeSpan duration)
    {
        var minutes = (int)duration.TotalMinutes;
        if (minutes < 1)
        {
            return "under 1 min";
        }
        if (minutes < 60)
        {
            return $"{minutes.ToString(CultureInfo.InvariantCulture)} min";
        }
        var hours = (minutes / 60).ToString(CultureInfo.InvariantCulture);
        return minutes % 60 == 0 ? $"{hours} h" : $"{hours} h {(minutes % 60).ToString(CultureInfo.InvariantCulture)} min";
    }

    // A zone as the Profile page names it, with its offset now: "Asia/Bangkok (UTC+07:00)", "UTC (UTC+00:00)".
    public static string ZoneLabel(TimeZoneInfo zone, DateTimeOffset now)
    {
        var offset = zone.GetUtcOffset(now);
        var sign = offset < TimeSpan.Zero ? "-" : "+";
        return $"{zone.Id} (UTC{sign}{offset.Duration().ToString(@"hh\:mm", CultureInfo.InvariantCulture)})";
    }

    // Every IANA zone this host knows, as (id, label) pairs ordered by the offset in force now, then by id: the one
    // listing of zones, which the Profile page's time-zone choices come from.
    public static IReadOnlyList<(string Id, string Label)> ZoneChoices(DateTimeOffset now) =>
        TimeZoneInfo.GetSystemTimeZones()
            .Where(zone => zone.HasIanaId)
            .OrderBy(zone => zone.GetUtcOffset(now))
            .ThenBy(zone => zone.Id, StringComparer.Ordinal)
            .Select(zone => (zone.Id, ZoneLabel(zone, now)))
            .ToList();

    // A stored or entered zone id read as a zone: true only for an IANA id this host knows ("Asia/Bangkok"); a Windows
    // id ("SE Asia Standard Time"), an offset ("+07:00"), an unknown name or anything over 64 characters is refused.
    public static bool TryZone(string? id, out TimeZoneInfo zone)
    {
        zone = TimeZoneInfo.Utc;
        if (string.IsNullOrWhiteSpace(id) || id.Length > 64
            || !TimeZoneInfo.TryFindSystemTimeZoneById(id, out var found) || !found.HasIanaId)
        {
            return false;
        }
        zone = found;
        return true;
    }

    // How long a stretch of work took ("45 min", "3.5 h", "23 h", "1 day", "2.3 days"): minutes under an hour, hours under a day
    // and days after that, one decimal with a trailing .0 dropped.
    public static string Duration(double hours)
    {
        if (hours < 1)
        {
            return $"{Math.Round(hours * 60, 0, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)} min";
        }
        if (hours < 24)
        {
            return $"{OneDecimal(hours)} h";
        }
        return Days(hours / 24);
    }

    // The wait between two key dates ("6 hours", "3.7 days", "44 days"): whole hours under a day, one decimal under ten days and
    // whole days from ten.
    public static string Gap(double days)
    {
        if (days < 1)
        {
            var hours = (int)Math.Round(days * 24, 0, MidpointRounding.AwayFromZero);
            return hours == 1 ? "1 hour" : $"{hours.ToString(CultureInfo.InvariantCulture)} hours";
        }
        return days >= 10 ? $"{Math.Round(days, 0, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)} days" : Days(days);
    }

    private static string Days(double days)
    {
        var text = OneDecimal(days);
        return text == "1" ? "1 day" : $"{text} days";
    }

    private static string OneDecimal(double value) =>
        Math.Round(value, 1, MidpointRounding.AwayFromZero).ToString("0.#", CultureInfo.InvariantCulture);
}
