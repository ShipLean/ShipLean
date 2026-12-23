using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Board;

// The tags on a card: a click on one turns it on or off in the board's filter.
public sealed class BoardCardTags(IPage page)
{
    public ILocator TagOn(ILocator card, string name) =>
        card.GetByTestId(BoardTestIds.CardTag).Filter(new LocatorFilterOptions { HasTextRegex = new($"^{System.Text.RegularExpressions.Regex.Escape(name)}$") });

    public ILocator FilterBar => page.GetByTestId(BoardTestIds.FilterBar);

    // Clicks the tag and waits for the board to be read again with (turningOn) or without the tag in the query.
    public async Task ClickAsync(ILocator card, string name, bool turningOn)
    {
        var read = await page.RunAndWaitForResponseAsync(
            () => TagOn(card, name).ClickAsync(),
            r => r.Request.Method == "GET" && r.Url.Contains("/api/boards/") && r.Url.Contains("tag=", StringComparison.Ordinal) == turningOn);
        read.Ok.ShouldBeTrue();
    }
}
