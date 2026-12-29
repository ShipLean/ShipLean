using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Journeys.BoardSettings;
using ShipLean.AcceptanceTests.Pages.AgentPanel;
using ShipLean.AcceptanceTests.Pages.Board;
using ShipLean.AcceptanceTests.Pages.Realtime;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.Agents;

// Joel moves a bug once. Each agent names the state that starts the next one, and after three in a row the chain stops:
// the item still moves, and it waits for a person.
[TestFixture]
public class AutomationChainJourneyTests : SeededAcceptanceTest
{
    [Test]
    public async Task AutomationChain_WhenEachAgentNamesTheNextState_ShouldStopAfterThree()
    {
        using var journey = new AutomationJourney(Page, BaseUrl, ConnectionString);
        await journey.ArrangeAsync("Chain relay", (["New", "Triaged"], "Active"), ([], "Resolved"), ([], "Closed"), ([], "Triaged"));
        var bug = await journey.CreateBugAsync("Passed from agent to agent");
        await using var tom = await SecondViewer.SignInAsTomAsync(Page, BaseUrl);
        var board = new BoardScreen(tom.Page);
        await board.OpenAsync("SHIP", "stories");
        await new LiveStatus(tom.Page).WaitUntilLiveAsync();
        var card = board.Card(bug.Key);
        var chip = new StateLockPart(card).Chip;

        await journey.MoveAsync(bug.Id, "Active");
        var first = await journey.LiveSessionAsync(bug.Id);
        await Expect(chip).ToBeVisibleAsync();
        await journey.ReportAsync(first, "response", AutomationJourney.Closing("Built.", "Resolved"));
        var second = await journey.LiveSessionAsync(bug.Id);
        await Expect(Lane(board, card).GetByTestId(BoardTestIds.Cell).Nth(BoardMoves.InReviewColumn).Filter(new() { Has = card })).ToHaveCountAsync(1);
        await Expect(chip).ToBeVisibleAsync();
        await journey.ReportAsync(second, "response", AutomationJourney.Closing("Reviewed.", "Closed"));
        var third = await journey.LiveSessionAsync(bug.Id);
        await journey.ReportAsync(third, "response", AutomationJourney.Closing("Noted.", "Triaged"));

        // The third answer's move is made, and starts nothing.
        await Expect(Lane(board, card).GetByTestId(BoardTestIds.Cell).Nth(BoardMoves.ReadyColumn).Filter(new() { Has = card })).ToHaveCountAsync(1);
        await Expect(chip).ToHaveCountAsync(0);
        (await journey.SessionCountAsync(bug.Id)).ShouldBe(3);
        await new WorkItemScreen(Page).OpenAsync("SHIP", bug.Key);
        // Anywhere in the panel: which session is current goes by the server's clock, and only the third one says this.
        await Expect(new AgentPanelScreen(Page).Panel.GetByTestId(AgentPanelTestIds.Result)
            .Filter(new() { HasText = "No automation started: 3 had run in a row without a person." })).ToHaveCountAsync(1);

        // A person's move starts the count again.
        await journey.MoveAsync(bug.Id, "Active");
        await journey.LiveSessionAsync(bug.Id);
        await Expect(chip).ToBeVisibleAsync();
        (await journey.SessionCountAsync(bug.Id)).ShouldBe(4);
    }

    private static ILocator Lane(BoardScreen board, ILocator card) => board.View.GetByTestId(BoardTestIds.Lane).Filter(new() { Has = card });
}
