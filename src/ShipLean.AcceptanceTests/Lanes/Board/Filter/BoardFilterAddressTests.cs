using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Board;
using ShipLean.AcceptanceTests.Pages.ItemPeek;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Board.Filter;

// The seeded Storefront stories board with its filter in the page's address. Nothing is written, so the class shares one database.
[TestFixture]
public class BoardFilterAddressTests : SeededAcceptanceTest
{
    [Test]
    public async Task Board_WhenReloadedWithAFilter_ShouldShowTheSameCards()
    {
        var board = new BoardScreen(Page);
        var filter = new BoardFilter(Page);
        var address = new BoardFilterAddress(Page);
        await board.OpenAsync("SHIP", "stories");
        await Expect(board.Card("SHIP-144")).ToBeVisibleAsync();

        await filter.FilterByKeywordAsync("SHIP-141");

        await Expect(Page).ToHaveURLAsync(new Regex(@"\?q=SHIP-141$"));
        await address.ReloadAsync();
        await Expect(board.Card("SHIP-141")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-144")).ToHaveCountAsync(0);
        await Expect(filter.Toggle).ToHaveTextAsync("Filter (1)");

        // A tag, opened as a link: Mobile is on SHIP-129 and not on the untagged SHIP-144.
        await address.OpenAsync("SHIP", "stories", "?tag=Mobile");
        await Expect(board.Card("SHIP-129")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-144")).ToHaveCountAsync(0);
        await Expect(filter.Toggle).ToHaveTextAsync("Filter (1)");
        await Expect(filter.Note).ToContainTextAsync("hidden by the filter");

        await address.ReloadAsync();
        await Expect(board.Card("SHIP-129")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-144")).ToHaveCountAsync(0);
    }

    [Test]
    public async Task Board_WhenAnItemIsOpenedAndClosed_ShouldKeepTheFilter()
    {
        var board = new BoardScreen(Page);
        var filter = new BoardFilter(Page);
        var address = new BoardFilterAddress(Page);
        var peek = new ItemPeekDialog(Page);
        await address.OpenAsync("SHIP", "stories", "?tag=Mobile");
        await Expect(board.Card("SHIP-129")).ToBeVisibleAsync();

        await board.Card("SHIP-129").GetByTestId(BoardTestIds.CardTitle).ClickAsync();

        await peek.WaitOpenAsync("SHIP-129");
        await Expect(Page).ToHaveURLAsync(new Regex(@"tag=Mobile.*item=SHIP-129$|item=SHIP-129.*tag=Mobile"));

        await Page.GoBackAsync();

        await peek.WaitClosedAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"\?tag=Mobile$"));
        await Expect(board.Card("SHIP-129")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-144")).ToHaveCountAsync(0);
        await Expect(filter.Toggle).ToHaveTextAsync("Filter (1)");
    }
}
