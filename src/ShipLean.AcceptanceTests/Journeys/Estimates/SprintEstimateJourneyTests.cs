using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Sprints;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.Estimates;

[TestFixture]
public class SprintEstimateJourneyTests : EstimateJourney
{
    [Test]
    public async Task Sprint_WhenProjectInTokens_ShouldShowATotalAndNoCapacity()
    {
        await SwitchToTokensAsync();
        var sprint = SeedIds.Sprints.Sprint24;
        var story = await CreateAsync("story", "Remember the basket", sprintId: sprint);
        await EstimateAsync(story, 200_000);
        await CreateAsync("task", "Keep it for a week", story, sprint);

        var page = new SprintBacklogPage(Page);
        await page.OpenAsync("SHIP", sprint);
        await Expect(page.Committed.GetByTestId(EstimateTestIds.Total)).ToHaveTextAsync(new Regex(@"^200k \+\d+\?$"));
        await Expect(page.Remaining).ToHaveTextAsync(new Regex(@"^200k\s*tokens$"));
        await Expect(Page.GetByTestId(SprintHeaderTestIds.TabBacklog)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(SprintHeaderTestIds.TabCapacity)).ToHaveCountAsync(0);

        await Page.GotoAsync(Links.SprintCapacity("SHIP", sprint));
        await Expect(Page).ToHaveURLAsync(new Regex($"/sprints/{sprint}/backlog$"));
        await Expect(Page.GetByTestId(SprintsTestIds.Table)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(SprintsTestIds.Capacity)).ToHaveCountAsync(0);

        (await page.PickStateAsync(story.Key, "Closed")).Ok.ShouldBeTrue();
        // Nothing else in the sprint has an estimate, so nothing is left.
        await Expect(page.Remaining).ToHaveTextAsync(new Regex(@"^0\s*tokens$"));
        await Expect(page.Committed.GetByTestId(EstimateTestIds.Total)).ToHaveTextAsync(new Regex(@"^200k \+\d+\?$"));
    }
}
