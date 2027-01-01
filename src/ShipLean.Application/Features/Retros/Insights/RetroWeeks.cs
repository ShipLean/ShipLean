using ShipLean.Application.Features.Retros.Store;

namespace ShipLean.Application.Features.Retros.Insights;

// Insights weeks run Monday to Sunday in UTC. A week's id is made from its Monday, so a week is the same column on every read.
// Insights and Search build their weeks here, so both apply the recurring rule to one series.
internal static class RetroWeeks
{
    // What Insights opens on, and the fewest weeks a series has there.
    public const int Short = 6;

    public static DateOnly MondayOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    public static Guid IdOf(DateOnly monday) => new(monday.DayNumber, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    // The week a point counts in: by the day it was logged.
    public static Guid SlotOf(DateTime logged) => IdOf(MondayOf(DateOnly.FromDateTime(logged.ToUniversalTime())));

    // Oldest first, from the week of the earliest point or closed action to this week, and at least `atLeast` weeks long.
    public static IReadOnlyList<RetroSeriesSprint> Series(IReadOnlyList<DateTime> logged, IReadOnlyList<RetroSeriesClosed> closed, int atLeast, DateOnly today)
    {
        var thisMonday = MondayOf(today);
        var days = logged.Select(at => DateOnly.FromDateTime(at.ToUniversalTime())).Concat(closed.Select(action => DateOnly.FromDateTime(action.CompletedAt.UtcDateTime))).ToList();
        var floor = thisMonday.AddDays(-7 * (atLeast - 1));
        var first = days.Count == 0 ? floor : new[] { MondayOf(days.Min()), floor }.Min();
        var result = new List<RetroSeriesSprint>();
        for (var monday = first; monday <= thisMonday; monday = monday.AddDays(7))
        {
            var sunday = monday.AddDays(6);
            result.Add(new RetroSeriesSprint(IdOf(monday), monday, sunday, sunday < today));
        }

        return result;
    }
}
