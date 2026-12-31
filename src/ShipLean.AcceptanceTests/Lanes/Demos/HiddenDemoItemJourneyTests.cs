using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Demos;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Demos;

// The item an agent works on for a Feature's demo is not work anyone plans: with sprints off, no backlog, board or task board shows it.
// Each page is first seen to show an item of the arrangement's own, found the same way.
[TestFixture]
public class HiddenDemoItemJourneyTests : FeatureDemoScenario
{
    [Test]
    [CancelAfter(240_000)]
    public async Task HiddenDemoItem_WhenADemoExists_ShouldBeOnNoBoardOrBacklog()
    {
        var world = await ArrangeReadyAsync("HIDE");
        var key = world.ProjectKey;
        await CreateAsync(world.ProjectId, "epic", "Storefront epic");
        await CreateAsync(world.ProjectId, "feature", "Saved cards");
        var story = await CreateAsync(world.ProjectId, "story", "A story with no Feature");
        await CreateAsync(world.ProjectId, "task", "A task with no Feature");
        var itemId = await DemoItemIdAsync(world);
        var hidden = await ScalarAsync<string>($"SELECT title FROM work_item WHERE id = '{itemId}'");
        hidden.ShouldBe($"{TopTitle} demo");

        // It is open work, so no list leaves it out only for being closed. It is also put in a column of the Stories board, so that
        // board can't leave it out only for being unplaced.
        await ExecuteAsync($"UPDATE work_item SET board_column_id = (SELECT board_column_id FROM work_item WHERE id = '{story.Id}') WHERE id = '{itemId}'");
        (await ScalarAsync<string>($"SELECT s.category FROM work_item w JOIN state s ON s.id = w.state_id WHERE w.id = '{itemId}'")).ShouldNotBe("completed");

        foreach (var (level, control) in new[] { ("epics", "Storefront epic"), ("features", "Saved cards"), ("stories", "A story with no Feature") })
        {
            await ShouldShowOnlyAsync(Links.Backlog(key, level), BacklogTestIds.Title, control, hidden);
            await ShouldShowOnlyAsync(Links.Board(key, level), BoardTestIds.CardTitle, control, hidden);
        }

        await ShouldShowOnlyAsync(Links.TaskBoards(key), TaskBoardsTestIds.RowTitle, "Saved cards", hidden);
        await ShouldShowOnlyAsync(Links.NoFeatureBoard(key), TaskboardTestIds.RowTitle, "A story with no Feature", hidden);
        await Expect(Page.GetByTestId(TaskboardTestIds.Card).Filter(new() { HasText = "A task with no Feature" })).ToHaveCountAsync(1);
        await Expect(Page.GetByTestId(TaskboardTestIds.Card).Filter(new() { HasText = hidden })).ToHaveCountAsync(0);

        // Hidden is not gone: the Demo page links to it.
        var demo = new FeatureDemoScreen(Page);
        await demo.OpenAsync(key, world.Top.Key);
        await Expect(demo.ItemLink).ToHaveCountAsync(1);
        await Expect(demo.ItemLink).ToHaveTextAsync(await ScalarAsync<string>($"SELECT key FROM work_item WHERE id = '{itemId}'"));
    }

    private async Task ShouldShowOnlyAsync(string url, string titleTestId, string control, string hidden)
    {
        await Page.GotoAsync(url);
        await Expect(Page.GetByTestId(titleTestId).Filter(new() { HasText = control })).ToHaveCountAsync(1);
        await Expect(Page.GetByTestId(titleTestId).Filter(new() { HasText = hidden })).ToHaveCountAsync(0);
    }
}
