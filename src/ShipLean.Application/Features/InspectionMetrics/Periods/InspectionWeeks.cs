using System.Globalization;
using ShipLean.Contracts.Views.InspectionMetrics;
using ShipLean.Core;

namespace ShipLean.Application.Features.InspectionMetrics.Periods;

// Weeks as periods, for a project with sprints off: each one is an InspectionSprint from Monday to Sunday, so every period rule
// (InspectionPeriods) applies to it as it does to a sprint. A week belongs to the quarter its Sunday falls in. Weeks have no gaps
// between them, so the weekend grace never applies to a past instant.
public static class InspectionWeeks
{
    // How far back weeks go. The first day comes from stored commit times, which can be any past instant.
    private const int MaxYears = 10;

    // Every week from the one holding first to the one holding today, the empty ones included, oldest first; none when first is
    // after today's week. No week starts earlier than MaxYears before today, so a day before that is in no week.
    public static IReadOnlyList<InspectionSprint> Since(DateOnly first, DateOnly today)
    {
        var weeks = new List<InspectionSprint>();
        var limit = today.AddYears(-MaxYears);
        // The first Monday on or after the limit.
        var earliest = InspectionWeek.MondayOf(limit.AddDays(6));
        var start = InspectionWeek.MondayOf(first);
        for (var monday = start < earliest ? earliest : start; monday <= InspectionWeek.MondayOf(today); monday = monday.AddDays(7))
        {
            var day = DisplayDate.DayMonth(monday);
            var name = monday.Year == today.Year ? $"Week of {day}" : $"Week of {day} {monday.Year.ToString(CultureInfo.InvariantCulture)}";
            weeks.Add(new InspectionSprint(InspectionWeek.IdOf(monday), name, monday, monday.AddDays(6), day));
        }
        return weeks;
    }

    // The window's facts must cover whole weeks: a quarter's first week can begin up to six days before the quarter does. It also
    // reaches two quarters back, for last quarter's change against the one before: six weeks shown don't get there on their own.
    public static InspectionWindow Widen(InspectionWindow window, DateOnly today)
    {
        var twoQuartersBack = InspectionPeriods.QuarterStart(today).AddMonths(-6);
        return window with { From = InspectionWeek.MondayOf(window.From < twoQuartersBack ? window.From : twoQuartersBack) };
    }
}
