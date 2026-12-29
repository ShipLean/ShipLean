using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.Estimates;

[TestFixture]
public class WorkItemEstimateJourneyTests : EstimateJourney
{
    [Test]
    public async Task WorkItem_WhenOwnEstimateCleared_ShouldShowTheSumAgain()
    {
        await SwitchToTokensAsync();
        var story = await CreateAsync("story", "Export the report");
        await EstimateAsync(await CreateAsync("task", "Write the file", story), 60_000);
        await EstimateAsync(await CreateAsync("task", "Send the file", story), 40_000);

        var screen = new WorkItemScreen(Page);
        await screen.OpenAsync("SHIP", story.Key);
        var input = Page.GetByTestId(EstimateTestIds.FieldInput);
        var note = Page.GetByTestId(EstimateTestIds.FieldNote);
        await Expect(input).ToHaveValueAsync("");
        await Expect(input).ToHaveAttributeAsync("placeholder", "Σ100k");

        await input.FillAsync("250k");
        (await screen.SaveAsync(story.Id)).Ok.ShouldBeTrue();
        await Page.ReloadAsync();
        await Expect(input).ToHaveValueAsync("250k");
        await Expect(Sum(note)).ToHaveTextAsync("Σ100k");

        await Page.GetByTestId(EstimateTestIds.UseSum).ClickAsync();
        await Expect(input).ToHaveValueAsync("");
        (await screen.SaveAsync(story.Id)).Ok.ShouldBeTrue();
        await Page.ReloadAsync();
        await Expect(input).ToHaveAttributeAsync("placeholder", "Σ100k");
        await Expect(input).ToHaveValueAsync("");
        await Expect(note).ToHaveTextAsync("Sum of 2 tasks");
    }
}
