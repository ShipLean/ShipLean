using System.Globalization;
using ShipLean.Application.Features.InspectionMetrics.Periods;
using ShipLean.Contracts.Views.InspectionMetrics;

namespace ShipLean.UnitTest.InspectionMetrics;

public class InspectionWeeksTests
{
    // Mutation: drop MondayOf from Widen, or the two quarters back.
    [Test]
    public void Widen_WhenWindowStartsLater_ShouldStartAtTheMondayTwoQuartersBack()
    {
        var window = new InspectionWindow(new DateOnly(2026, 7, 1), new DateOnly(2026, 11, 18), []);

        var widened = InspectionWeeks.Widen(window, window.To);

        // Two quarters back from Q4 is 1 Apr 2026, a Wednesday.
        widened.From.ShouldBe(new DateOnly(2026, 3, 30));
    }

    [Test]
    public void Widen_WhenWindowStartsEarlier_ShouldStartAtTheMondayOfItsFirstDay()
    {
        var window = new InspectionWindow(new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 18), []);

        var widened = InspectionWeeks.Widen(window, window.To);

        widened.From.ShouldBe(new DateOnly(2025, 12, 29));
    }

    // Mutation: always leave the year out of the name.
    [Test]
    public void Since_WhenAWeekStartsInAnotherYear_ShouldNameTheYear()
    {
        var weeks = InspectionWeeks.Since(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 5));

        weeks.Select(w => (w.Name, w.ShortName)).ShouldBe([("Week of 29 Dec 2025", "29 Dec"), ("Week of 5 Jan", "5 Jan")]);
    }

    // Ten years before Wednesday 18 Nov 2026 is Friday 18 Nov 2016, so the earliest week starts on Monday 21 Nov 2016.
    // Mutation: remove the limit from Since, or start at the week holding it.
    [TestCase("0001-01-01", "2016-11-21", false)]
    [TestCase("1970-01-01", "2016-11-21", false)]
    [TestCase("2016-11-20", "2016-11-21", false)]
    [TestCase("2016-11-21", "2016-11-21", true)]
    [TestCase("2016-11-28", "2016-11-28", true)]
    public void Since_WhenFirstIsAroundTenYearsBack_ShouldGoNoFurtherThanTheLimit(string first, string firstMonday, bool inAWeek)
    {
        var day = DateOnly.Parse(first, CultureInfo.InvariantCulture);

        var weeks = InspectionWeeks.Since(day, new DateOnly(2026, 11, 18));

        weeks[0].StartDate.ShouldBe(DateOnly.Parse(firstMonday, CultureInfo.InvariantCulture));
        (InspectionPeriods.SprintOf(weeks, day) is not null).ShouldBe(inAWeek);
    }

    // A commit can be dated a day ahead: on a Sunday that is next week, which has no period yet.
    [Test]
    public void Since_WhenFirstIsAfterThisWeek_ShouldBeEmpty()
    {
        var weeks = InspectionWeeks.Since(new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 22));

        weeks.ShouldBeEmpty();
    }

    [Test]
    public void IsId_WhenNotAMondaysId_ShouldBeFalse()
    {
        InspectionWeek.IsId(InspectionWeek.IdOf(new DateOnly(2026, 11, 2))).ShouldBeTrue();
        InspectionWeek.IsId(InspectionWeek.IdOf(new DateOnly(2026, 11, 3))).ShouldBeFalse();
        InspectionWeek.IsId(new Guid("00000007-0000-4000-8000-000000000020")).ShouldBeFalse();
    }
}
