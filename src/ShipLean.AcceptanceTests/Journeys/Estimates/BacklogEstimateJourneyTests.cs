using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Backlog;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.Estimates;

[TestFixture]
public class BacklogEstimateJourneyTests : EstimateJourney
{
    [Test]
    public async Task Backlog_WhenTaskEstimated_ShouldAddUpToItsFeature()
    {
        await SwitchToTokensAsync();
        var feature = await CreateAsync("feature", "Checkout in one step");
        var story = await CreateAsync("story", "Pay from the basket", feature);
        var task = await CreateAsync("task", "Basket total", story);
        await EstimateAsync(await CreateAsync("task", "Payment button", story), 40_000);

        var screen = new WorkItemScreen(Page);
        await screen.OpenAsync("SHIP", task.Key);
        await Page.GetByTestId(EstimateTestIds.FieldInput).FillAsync("60k");
        (await screen.SaveAsync(task.Id)).Ok.ShouldBeTrue();

        var features = new LevelBacklog(Page);
        var featureCell = features.Row(feature.Key).GetByTestId(BacklogTestIds.LevelPoints);
        await features.OpenAsync("SHIP", "features");
        await Expect(Sum(featureCell)).ToHaveTextAsync("Σ100k");
        await Expect(Own(featureCell)).ToHaveCountAsync(0);

        var stories = new StoriesBacklog(Page);
        var storyCell = stories.Row(story.Key).GetByTestId(BacklogTestIds.Points);
        await stories.OpenAsync("SHIP");
        await Expect(Sum(storyCell)).ToHaveTextAsync("Σ100k");
        await storyCell.ClickAsync();
        var input = Page.GetByTestId(EstimateTestIds.Input);
        await input.FillAsync("150k");
        var saved = await Page.RunAndWaitForApiAsync(
            $"/api/work-items/{story.Id}", "PATCH", () => input.PressAsync("Enter"));
        saved.Ok.ShouldBeTrue(await saved.TextAsync());
        await Expect(Own(storyCell)).ToHaveTextAsync("150k");
        await Expect(Sum(storyCell)).ToHaveTextAsync("Σ100k");

        await features.OpenAsync("SHIP", "features");
        await Expect(Sum(featureCell)).ToHaveTextAsync("Σ150k");

        await screen.OpenAsync("SHIP", feature.Key);
        await Page.GetByTestId(EstimateTestIds.FieldInput).FillAsync("300k");
        (await screen.SaveAsync(feature.Id)).Ok.ShouldBeTrue();

        await features.OpenAsync("SHIP", "features");
        await Expect(Own(featureCell)).ToHaveTextAsync("300k");
        await Expect(Sum(featureCell)).ToHaveTextAsync("Σ150k");
        await Page.ReloadAsync();
        await Expect(Own(featureCell)).ToHaveTextAsync("300k");
        await Expect(Sum(featureCell)).ToHaveTextAsync("Σ150k");
    }
}
