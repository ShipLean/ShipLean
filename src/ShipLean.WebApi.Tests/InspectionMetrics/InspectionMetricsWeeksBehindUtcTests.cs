using ShipLean.TestSupport;

namespace ShipLean.WebApi.Tests.InspectionMetrics;

// Read from New York on 6 Jan 2027. Clocks there go back on Sunday 1 Nov 2026, from UTC-4 to UTC-5, so that Sunday ends at
// 05:00 UTC on Monday. Each commit below is after midnight UTC on a Monday.
[TestFixture]
public class InspectionMetricsWeeksBehindUtcTests : InspectionMetricsWeeksScenario
{
    private string _clockChangeSunday = string.Empty;
    private string _clockChangeMonday = string.Empty;
    private string _newYearMonday = string.Empty;
    private string _newYearSunday = string.Empty;

    protected override bool SprintsEnabled => false;

    protected override string ViewerTimeZone => "America/New_York";

    protected override DateTimeOffset Now => Utc(12, 30, 17, 0).AddDays(7);

    protected override async Task ArrangeTasksAsync()
    {
        // Sunday 1 Nov 23:30 and Monday 2 Nov 00:30 in New York.
        _clockChangeSunday = await EndedAsync(Utc(11, 2, 4, 30));
        _clockChangeMonday = await EndedAsync(Utc(11, 2, 5, 30));
        // Monday 28 Dec 00:30 and Sunday 3 Jan 23:30 in New York.
        _newYearMonday = await EndedAsync(Utc(12, 28, 5, 30));
        _newYearSunday = await EndedAsync(Utc(12, 28, 4, 30).AddDays(7));
    }

    // Mutation: take a task's week from UTC, or with the offset in force before the clocks changed.
    [Test]
    public async Task Get_WhenTheWeekHasAClockChange_ShouldEndItAtTheViewersSundayMidnight()
    {
        var view = await GetAsync("?range=all");

        view.Periods.Single(p => p.ShortName == "26 Oct").Dots.Select(d => d.TaskKey).ShouldBe([_clockChangeSunday]);
        view.Periods.Single(p => p.ShortName == "2 Nov").Dots.Select(d => d.TaskKey).ShouldBe([_clockChangeMonday]);
    }

    // Mutation: put a week in the quarter its Monday falls in.
    [Test]
    public async Task Get_WhenAWeekRunsIntoTheNewYear_ShouldPutItInTheQuarterOfItsSunday()
    {
        var view = await GetAsync("?range=all");

        var week = view.Periods.Single(p => p.ShortName == "28 Dec");
        (week.Name, week.StartDate, week.EndDate, week.Quarter).ShouldBe(
            ("Week of 28 Dec 2026", new DateOnly(2026, 12, 28), new DateOnly(2027, 1, 3), "Q1 2027"));
        week.Dots.Select(d => d.TaskKey).ShouldBe([_newYearMonday, _newYearSunday]);
        view.Quarters.Single(q => q.Quarter == "Q1 2027").PeriodIds.ShouldContain(week.Id);
        view.Quarters.Single(q => q.Quarter == "Q4 2026").PeriodIds.ShouldNotContain(week.Id);
    }

    private async Task<string> EndedAsync(DateTimeOffset at)
    {
        var task = await ItemAsync("task", at.AddDays(-2));
        await MoveAsync(task.Id, 2, at.AddDays(-1), SeedIds.States.Empt.TaskActive);
        await CommitAsync(task.Id, at);
        return task.Key;
    }
}
