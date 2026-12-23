using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Board;

namespace ShipLean.AcceptanceTests.Lanes.Board.Filter;

// The seeded Stories board, filtered by tag from the Tags menu. Nothing is written, so the class shares one database.
[TestFixture]
public class BoardTagFilterTests : SeededAcceptanceTest
{
    [Test]
    public async Task Board_WhenFilteredByTag_ShouldShowOnlyItsCardsAndKeepWipCounts()
    {
        var board = new BoardScreen(Page);
        var menu = new BoardTagsMenu(Page);
        await board.OpenAsync("SHIP", "stories");
        await Expect(board.Card("SHIP-144")).ToBeVisibleAsync();
        var readyBefore = await board.Count("Ready").InnerTextAsync();
        await menu.OpenAsync();

        await menu.ToggleAsync("Mobile");

        await Expect(menu.Button).ToContainTextAsync("Tags: Mobile");
        await Expect(board.Card("SHIP-144")).ToHaveCountAsync(0);
        foreach (var key in new[] { "SHIP-118", "SHIP-129", "SHIP-151", "SHIP-153" })
        {
            await Expect(board.Card(key)).ToBeVisibleAsync();
        }

        await Expect(menu.Count).ToHaveTextAsync(new Regex(@"^4 of \d+ cards$"));
        await Expect(board.Count("Ready")).ToHaveTextAsync(readyBefore);
    }

    [Test]
    public async Task Board_WhenAllTagsMustMatch_ShouldShowTheOneCardWithBoth()
    {
        var board = new BoardScreen(Page);
        var menu = new BoardTagsMenu(Page);
        await board.OpenAsync("SHIP", "stories");
        await menu.OpenAsync();
        await menu.ToggleAsync("Mobile");
        await menu.ToggleAsync("Blocked");
        await Expect(board.Card("SHIP-118")).ToBeVisibleAsync();

        await menu.ChooseMatchAsync("All");

        await Expect(board.Card("SHIP-129")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-118")).ToHaveCountAsync(0);
        await Expect(board.Card("SHIP-151")).ToHaveCountAsync(0);
        await Expect(board.Card("SHIP-153")).ToHaveCountAsync(0);
    }
}
