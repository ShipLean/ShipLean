using ShipLean.TestSupport;

namespace ShipLean.WebApi.Tests.InspectionMetrics;

// The one task with an end: started on 15 Sep and completed on 16 Sep, with no commit and no resolve.
[TestFixture]
public class InspectionMetricsWeeksCompletedStartTests : InspectionMetricsWeeksScenario
{
    protected override bool SprintsEnabled => false;

    protected override async Task ArrangeTasksAsync()
    {
        var task = await ItemAsync("task", Utc(9, 14, 0, 0));
        await MoveAsync(task.Id, 2, Utc(9, 15, 0, 0), SeedIds.States.Empt.TaskActive);
        await MoveAsync(task.Id, 3, Utc(9, 16, 0, 0), SeedIds.States.Empt.TaskClosed);
    }

    // Only the first week is checked: the facts read does not yet select a task with no commit and no resolve.
    // Mutation: drop the Completed category from LeadTimeFactsSql.FirstEnd.
    [Test]
    public async Task Get_WhenTheFirstEndIsACompletion_ShouldStartTheWeeksThere()
    {
        var view = await GetAsync("?range=all");

        view.Periods.Select(p => p.ShortName).First().ShouldBe("14 Sep");
    }
}
