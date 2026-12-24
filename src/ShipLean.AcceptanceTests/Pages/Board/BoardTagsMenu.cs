using System.Text.RegularExpressions;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Board;

// The Tags menu of the board's filter bar.
public sealed class BoardTagsMenu(IPage page)
{
    public ILocator Button => page.GetByTestId(BoardTestIds.TagsOpen);

    public ILocator Panel => page.GetByTestId(BoardTestIds.TagsMenu);

    public ILocator Count => page.GetByTestId(BoardTestIds.TagsCount);

    // A tag's row: its label holds the name and the count, nothing else.
    public ILocator Option(string tag) =>
        page.GetByTestId(BoardTestIds.TagsOption).Filter(new LocatorFilterOptions { HasTextRegex = new Regex($"^{Regex.Escape(tag)}\\d+$") });

    public ILocator Match(string mode) =>
        page.GetByTestId(BoardTestIds.TagsMatch).Filter(new LocatorFilterOptions { HasTextRegex = new Regex($"^{mode}$") });

    // Opens the filter bar and the menu.
    public async Task OpenAsync()
    {
        await page.GetByTestId(BoardTestIds.FilterToggle).ClickAsync();
        await Button.ClickAsync();
        await Panel.WaitForAsync();
    }

    // Ticks or unticks a tag and waits for the board to be read again with the new filter.
    public async Task ToggleAsync(string tag)
    {
        var read = await page.RunAndWaitForResponseAsync(
            () => Option(tag).ClickAsync(),
            r => r.Request.Method == "GET" && r.Url.Contains("/api/boards/"));
        read.Ok.ShouldBeTrue();
    }

    public async Task ChooseMatchAsync(string mode)
    {
        var read = await page.RunAndWaitForResponseAsync(
            () => Match(mode).ClickAsync(),
            r => r.Request.Method == "GET" && r.Url.Contains("/api/boards/"));
        read.Ok.ShouldBeTrue();
    }
}
