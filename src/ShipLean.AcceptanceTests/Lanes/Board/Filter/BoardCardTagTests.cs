using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Board;

namespace ShipLean.AcceptanceTests.Lanes.Board.Filter;

// The seeded Storefront stories board: SHIP-118, 129, 151 and 153 carry the Mobile tag, SHIP-144 does not. Nothing is written.
[TestFixture]
public class BoardCardTagTests : SeededAcceptanceTest
{
    [Test]
    public async Task Board_WhenATagOnACardIsClicked_ShouldShowOnlyCardsWithIt()
    {
        var board = new BoardScreen(Page);
        var tags = new BoardCardTags(Page);
        await board.OpenAsync("SHIP", "stories");
        await Expect(board.Card("SHIP-144")).ToBeVisibleAsync();
        await Expect(tags.FilterBar).ToHaveCountAsync(0);

        await tags.ClickAsync(board.Card("SHIP-129"), "Mobile", turningOn: true);

        await Expect(board.Card("SHIP-144")).ToHaveCountAsync(0);
        await Expect(board.Card("SHIP-118")).ToBeVisibleAsync();
        await Expect(board.Card("SHIP-129")).ToBeVisibleAsync();
        await Expect(tags.FilterBar).ToBeVisibleAsync();
        await Expect(tags.TagOn(board.Card("SHIP-129"), "Mobile")).ToHaveAttributeAsync("aria-pressed", "true");

        await tags.ClickAsync(board.Card("SHIP-129"), "Mobile", turningOn: false);

        await Expect(board.Card("SHIP-144")).ToBeVisibleAsync();
        await Expect(tags.TagOn(board.Card("SHIP-129"), "Mobile")).ToHaveAttributeAsync("aria-pressed", "false");
    }
}
