using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Rituals;

// The Rituals page of a project: the side menu item and the list of rituals with its New ritual button.
public sealed class RitualsListPage(IPage page)
{
    public ILocator MenuItem => page.GetByTestId(RitualsTestIds.MenuItem);

    public ILocator ListPage => page.GetByTestId(RitualsTestIds.RitualsPage);

    public ILocator Rows => page.GetByTestId(RitualsTestIds.Row);

    public ILocator NewRitual => page.GetByTestId(RitualsTestIds.NewRitual);

    public ILocator RowOf(string name) => Rows.Filter(new() { HasText = name });

    public static string Path(string projectKey) => $"/p/{projectKey}/rituals";

    public async Task OpenAsync(string projectKey)
    {
        await page.GotoAsync(Path(projectKey));
        await Assertions.Expect(Rows.First).ToBeVisibleAsync();
    }
}
