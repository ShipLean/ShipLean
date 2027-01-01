using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.FeatureBoard;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Taskboard.TaskBoards;

// The Task boards list of the seeded Storefront project, signed in as Joel, from its own address: a row opens that Feature's board.
[TestFixture]
public class TaskBoardsJourneyTests : SeededAcceptanceTest
{
    [Test]
    public async Task TaskBoards_WhenARowIsOpened_ShouldShowThatFeaturesBoard()
    {
        await Page.GotoAsync(Links.TaskBoards("SHIP"));
        var row = Page.GetByTestId(TaskBoardsTestIds.Row).Filter(new() { HasTextString = "Checkout v2" });

        await row.GetByTestId(TaskBoardsTestIds.Stories).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($"{Links.FeatureBoard("SHIP", "SHIP-101")}$"));
        await Expect(new FeatureBoardPage(Page).Header).ToContainTextAsync("Checkout v2");
    }
}
