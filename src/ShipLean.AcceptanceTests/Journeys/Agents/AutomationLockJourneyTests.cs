using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Journeys.BoardSettings;
using ShipLean.AcceptanceTests.Pages.AgentPanel;
using ShipLean.AcceptanceTests.Pages.Board;
using ShipLean.AcceptanceTests.Pages.ItemPeek;
using ShipLean.AcceptanceTests.Pages.Realtime;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Mcp;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.Agents;

// Joel moves a bug into Active, which an automation sends to an agent. While the agent works, the state is locked for Joel, for
// Tom who watches the board, and for an agent calling over MCP. It opens again however the agent ends, or when Joel presses Stop.
[TestFixture]
public class AutomationLockJourneyTests : SeededAcceptanceTest
{
    private AutomationJourney _journey = null!;
    private SecondViewer _tom = null!;

    private BoardScreen Toms => new(_tom.Page);

    [SetUp]
    public async Task OpenTomsBrowserAsync()
    {
        _journey = new AutomationJourney(Page, BaseUrl, ConnectionString);
        _tom = await SecondViewer.SignInAsTomAsync(Page, BaseUrl);
    }

    [TearDown]
    public async Task CloseTomsBrowserAsync()
    {
        _journey.Dispose();
        await _tom.DisposeAsync();
    }

    [Test]
    public async Task AutomationLock_WhenAMoveStartsAnAgent_ShouldLockTheCardForEveryone()
    {
        await _journey.ArrangeAsync("Lock relay", (["New", "Triaged"], "Active"));
        var bug = await _journey.CreateBugAsync("Locked for everyone");
        await WatchTheBoardAsync();
        var joels = new BoardScreen(Page);
        await joels.OpenAsync("SHIP", "stories");
        var lockOnTom = new StateLockPart(Toms.Card(bug.Key));
        await Expect(Toms.Card(bug.Key)).ToBeVisibleAsync();
        await Expect(lockOnTom.Chip).ToHaveCountAsync(0);

        await new BoardMoves(Page).DragToCellAsync(joels.Card(bug.Key), Cell(joels, bug.Key, BoardMoves.InProgressColumn));

        await Expect(lockOnTom.Chip).ToContainTextAsync("Lock relay");
        await Expect(lockOnTom.Icon).ToBeVisibleAsync();
        var session = await _journey.LiveSessionAsync(bug.Id);
        await _journey.ReportAsync(session, "thought", "Reading the bug");
        await Expect(lockOnTom.Chip).ToContainTextAsync("Lock relay is working");

        var toms = new BoardMoves(_tom.Page);
        await toms.DropOnCellAsync(Toms.Card(bug.Key), Cell(Toms, bug.Key, BoardMoves.InReviewColumn));

        // Tom also has the toast that says Joel moved it. One wait for the text and the link together: the toast goes away by itself.
        await Expect(toms.Toasts.Filter(new()
        {
            HasText = $"{bug.Key} stays in Active: Lock relay has been working on it since",
            Has = _tom.Page.GetByTestId(ComponentTestIds.ToastAction),
        })).ToHaveCountAsync(1);
        await Expect(CardIn(Toms, bug.Key, BoardMoves.InProgressColumn)).ToHaveCountAsync(1);
        (await _journey.StateOfAsync(bug.Id)).ShouldBe("Active");
    }

    [Test]
    public async Task AutomationLock_WhenTheAgentEndsWithTheClosingText_ShouldUnlockAndMoveTheItem()
    {
        var (bug, session) = await StartAgentAsync("Closing relay", "Moved by the agent");

        await _journey.ReportAsync(session, "response", AutomationJourney.Closing("The cause is a stale cache.", "Resolved"));

        await Expect(CardIn(Toms, bug.Key, BoardMoves.InReviewColumn)).ToHaveCountAsync(1);
        await Expect(new StateLockPart(Toms.Card(bug.Key)).Chip).ToHaveCountAsync(0);
        await new WorkItemScreen(Page).OpenAsync("SHIP", bug.Key);
        await Expect(new AgentPanelScreen(Page).Result).ToContainTextAsync("Next state: Resolved. Moved from Active to Resolved.");
        var moveByAgent = Page.GetByTestId(WorkItemTestIds.Revision)
            .Filter(new() { Has = Page.GetByTestId(WorkItemTestIds.RevisionWho).Filter(new() { HasText = "Closing relay" }) });
        await Expect(moveByAgent.GetByTestId(WorkItemTestIds.RevisionChange).Filter(new() { HasText = "Resolved" })).ToHaveCountAsync(1);
        var comment = Page.GetByTestId(WorkItemTestIds.CommentBody);
        await Expect(comment).ToContainTextAsync("The cause is a stale cache.");
        await Expect(comment).Not.ToContainTextAsync("shiplean-state");
        await Expect(comment).Not.ToContainTextAsync("Resolved");
    }

    [Test]
    public async Task AutomationLock_WhenTheAgentFails_ShouldUnlockAndLeaveTheItem()
    {
        var (bug, session) = await StartAgentAsync("Failing relay", "The agent fails on it");

        await _journey.ReportAsync(session, "error", AutomationJourney.Closing("The build broke.", "Resolved"));

        await Expect(new StateLockPart(Toms.Card(bug.Key)).Chip).ToHaveCountAsync(0);
        await Expect(CardIn(Toms, bug.Key, BoardMoves.InProgressColumn)).ToHaveCountAsync(1);
        (await _journey.StateOfAsync(bug.Id)).ShouldBe("Active");
        await new WorkItemScreen(Page).OpenAsync("SHIP", bug.Key);
        var panel = new AgentPanelScreen(Page);
        await Expect(panel.State).ToHaveAttributeAsync("data-state", "failed");
        await Expect(new StateLockPart(Page.GetByTestId(WorkItemTestIds.Screen)).Bar).ToHaveCountAsync(0);
    }

    [Test]
    public async Task AutomationLock_WhenAPersonPressesStop_ShouldUnlockAtOnce()
    {
        var (bug, _) = await StartAgentAsync("Stopped relay", "Joel stops it");
        var joels = new BoardScreen(Page);
        await joels.OpenAsync("SHIP", "stories");
        var lockBehind = new StateLockPart(joels.Card(bug.Key));
        await Expect(lockBehind.Chip).ToBeVisibleAsync();

        await joels.Card(bug.Key).GetByTestId(BoardTestIds.CardTitle).ClickAsync();
        var modal = new ItemPeekDialog(Page);
        await modal.WaitOpenAsync(bug.Key);
        var lockInModal = new StateLockPart(modal.Dialog);
        await Expect(lockInModal.Bar).ToBeVisibleAsync();
        var panel = new AgentPanelScreen(Page);
        await Page.RunAndWaitForApiAsync($"/api/work-items/{bug.Id}/agent-session/stop", "POST", () => panel.Stop.ClickAsync());

        // The agent has confirmed nothing, and the item is free already.
        await Expect(panel.Stopping).ToBeVisibleAsync();
        await Expect(lockInModal.Bar).ToHaveCountAsync(0);
        await modal.Close.ClickAsync();
        await modal.WaitClosedAsync();
        await Expect(joels.Card(bug.Key)).ToBeVisibleAsync();
        await Expect(lockBehind.Chip).ToHaveCountAsync(0);
        await Expect(new StateLockPart(Toms.Card(bug.Key)).Chip).ToHaveCountAsync(0);

        var moved = await new BoardMoves(_tom.Page).DragToCellAsync(Toms.Card(bug.Key), Cell(Toms, bug.Key, BoardMoves.InReviewColumn));

        moved.Ok.ShouldBeTrue();
        (await _journey.StateOfAsync(bug.Id)).ShouldBe("Resolved");
    }

    [Test]
    public async Task AutomationLock_WhenAnMcpAgentMovesTheItem_ShouldRefuseWithStateLocked()
    {
        var (bug, _) = await StartAgentAsync("Mcp relay", "An agent tries over MCP");
        var token = await Host.IssueAgentToken(TestUser.Joel, new HashSet<string> { "shiplean:read", "shiplean:write" }, clientName: "Claude Code");
        await using var mcp = await McpTestClient.ConnectAsync(new Uri($"{BaseUrl}/mcp"), token);

        var refused = await mcp.CallToolAsync("update_progress", new Dictionary<string, object?> { ["item"] = bug.Key, ["state"] = "Resolved", ["note"] = "Fixed." });

        refused.IsError.ShouldBe(true);
        var error = refused.StructuredContent!.Value.GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe("state_locked");
        error.GetProperty("message").GetString()!.ShouldContain("Mcp relay");
        (await _journey.StateOfAsync(bug.Id)).ShouldBe("Active");

        var noted = await mcp.CallToolAsync("update_progress", new Dictionary<string, object?> { ["item"] = bug.Key, ["note"] = "Still looking." });

        noted.IsError.ShouldNotBe(true, noted.StructuredContent?.ToString());
        await Expect(new StateLockPart(Toms.Card(bug.Key)).Chip).ToContainTextAsync("Mcp relay");
    }

    // A bug moved into Active with its agent at work, and Tom's board showing it locked.
    private async Task<((Guid Id, string Key) Bug, Guid Session)> StartAgentAsync(string agentName, string title)
    {
        await _journey.ArrangeAsync(agentName, (["New", "Triaged"], "Active"));
        var bug = await _journey.CreateBugAsync(title);
        await _journey.MoveAsync(bug.Id, "Active");
        var session = await _journey.LiveSessionAsync(bug.Id);
        await WatchTheBoardAsync();
        await Expect(new StateLockPart(Toms.Card(bug.Key)).Chip).ToContainTextAsync(agentName);
        return (bug, session);
    }

    private async Task WatchTheBoardAsync()
    {
        await Toms.OpenAsync("SHIP", "stories");
        await new LiveStatus(_tom.Page).WaitUntilLiveAsync();
    }

    // A track of the lane the card is in.
    private static ILocator Cell(BoardScreen board, string key, int track) =>
        board.View.GetByTestId(BoardTestIds.Lane).Filter(new() { Has = board.Card(key) }).GetByTestId(BoardTestIds.Cell).Nth(track);

    private static ILocator CardIn(BoardScreen board, string key, int track) => Cell(board, key, track).Filter(new() { Has = board.Card(key) });
}
