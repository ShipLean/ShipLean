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
