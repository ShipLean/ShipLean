using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Settings;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Findings;

// The Findings page of a project, its side menu item and the Findings panel in Storefront's (SHIP) General settings.
public sealed class FindingsPage(IPage page)
{
    public ILocator Header => page.GetByTestId(FindingsTestIds.Header);

    public ILocator NameRows => page.GetByTestId(FindingsTestIds.NameRow);

    public ILocator AgentRows => page.GetByTestId(FindingsTestIds.AgentRow);

    public ILocator Empty => page.GetByTestId(FindingsTestIds.Empty);

    public ILocator Off => page.GetByTestId(FindingsTestIds.Off);

    public ILocator MenuItem => page.GetByTestId(FindingsTestIds.MenuItem);

    public ILocator NotFound => page.GetByTestId(PagesTestIds.NotFound);

    public ILocator NameRow(string name) => NameRows.Filter(new() { HasText = name });

    public async Task OpenAsync(string project = "SHIP") => await page.GotoAsync($"/p/{project}/findings");

    // Turns Findings on, naming the app, the way an admin does.
    public async Task TurnOnAsync(string appName)
    {
        var settings = new SettingsDraftPage(page);
        await settings.OpenAsync();
        await page.GetByTestId(FindingsTestIds.SettingsEnabled).CheckAsync();
        await page.GetByTestId(FindingsTestIds.SettingsAppName).FillAsync(appName);
        (await settings.SaveAsync()).Ok.ShouldBeTrue();
    }

    public async Task TurnOffAsync()
    {
        var settings = new SettingsDraftPage(page);
        await settings.OpenAsync();
        await page.GetByTestId(FindingsTestIds.SettingsEnabled).UncheckAsync();
        (await settings.SaveAsync()).Ok.ShouldBeTrue();
    }
}
