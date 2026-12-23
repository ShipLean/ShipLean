using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Board;
using ShipLean.AcceptanceTests.Pages.ItemPeek;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Board.Filter;

// One run through the tag filter on the seeded Stories board: the menu, the address, an item opened and closed, a tag
// on a card, and Clear. Nothing is written, so the class shares one database.
[TestFixture]
public class BoardTagsJourneyTests : SeededAcceptanceTest
{
    [Test]
    public async Task Board_WhenFilteredByTagFromTheMenu_ShouldKeepItThroughAReloadAnItemAndACardClick()
    {
        var board = new BoardScreen(Page);
        var menu = new BoardTagsMenu(Page);
        var filter = new BoardFilter(Page);
        var address = new BoardFilterAddress(Page);
        var cardTags = new BoardCardTags(Page);
        var peek = new ItemPeekDialog(Page);
        await board.OpenAsync("SHIP", "stories");
        await Expect(board.Card("SHIP-144")).ToBeVisibleAsync();
        await menu.OpenAsync();

        await menu.ToggleAsync("Mobile");

        foreach (var key in new[] { "SHIP-118", "SHIP-129", "SHIP-151", "SHIP-153" })
        {
            await Expect(board.Card(key)).ToBeVisibleAsync();
        }

        await Expect(board.Card("SHIP-144")).ToHaveCountAsync(0);

        await menu.ToggleAsync("Blocked");
        await menu.ChooseMatchAsync("All");

        await Expect(board.Card("SHIP-129")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-118")).ToHaveCountAsync(0);
        await Expect(board.Card("SHIP-151")).ToHaveCountAsync(0);
        await Expect(board.Card("SHIP-153")).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(BoardTestIds.Card)).ToHaveCountAsync(1);

        await address.ReloadAsync();

        await Expect(board.Card("SHIP-129")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-118")).ToHaveCountAsync(0);
        await menu.OpenAsync();
        await Expect(menu.Match("All")).ToHaveAttributeAsync("aria-pressed", "true");

        await board.Card("SHIP-129").GetByTestId(BoardTestIds.CardTitle).ClickAsync();
        await peek.WaitOpenAsync("SHIP-129");
        await Page.GoBackAsync();
        await peek.WaitClosedAsync();

        await Expect(board.Card("SHIP-129")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-118")).ToHaveCountAsync(0);

        // Blocked off on the card: Mobile stays, so its four cards come back.
        var read = await Page.RunAndWaitForResponseAsync(
            () => cardTags.TagOn(board.Card("SHIP-129"), "Blocked").ClickAsync(),
            r => r.Request.Method == "GET" && r.Url.Contains("/api/boards/") && r.Url.Contains("tag=", StringComparison.Ordinal)
                 && !r.Url.Contains("Blocked", StringComparison.OrdinalIgnoreCase));
        read.Ok.ShouldBeTrue();
        await Expect(board.Card("SHIP-118")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-144")).ToHaveCountAsync(0);

        var cleared = await Page.RunAndWaitForResponseAsync(
            () => filter.Clear.ClickAsync(),
            r => r.Request.Method == "GET" && r.Url.Contains("/api/boards/") && !r.Url.Contains("tag=", StringComparison.Ordinal));
        cleared.Ok.ShouldBeTrue();
        await Expect(board.Card("SHIP-144")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-129")).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"^[^?]*$"));
    }
}
