namespace ShipLean.WebApi.Tests.InspectionMetrics;

// The shared history plus one task whose only commit is dated year 1.
[TestFixture]
public class InspectionMetricsWeeksAncientCommitTests : InspectionMetricsWeeksScenario
{
    private string _ancient = string.Empty;

    protected override bool SprintsEnabled => false;

    protected override async Task ArrangeTasksAsync()
    {
        await base.ArrangeTasksAsync();
        var task = await ItemAsync("task", Utc(9, 1, 0, 0));
        await CommitAsync(task.Id, new DateTimeOffset(1, 1, 1, 0, 0, 0, TimeSpan.Zero));
        _ancient = task.Key;
    }

    // Mutation: remove the limit from InspectionWeeks.Since.
    [Test]
    public async Task Get_WhenACommitIsDatedYearOne_ShouldGoBackTenYearsAndLeaveItsTaskOut()
    {
        var view = await GetAsync("?range=all");

        // Ten years before 18 Nov 2026 is Friday 18 Nov 2016.
        view.Periods[0].StartDate.ShouldBe(new DateOnly(2016, 11, 21));
        view.Periods.Count.ShouldBe(522);
        view.Periods.SelectMany(p => p.Dots).Select(d => d.TaskKey).ShouldBe([Resolved, Sunday, Monday]);
        view.LeftOut.Select(t => t.Key).ShouldNotContain(_ancient);
    }
}
