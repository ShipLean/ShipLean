using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.AcceptanceTests.Pages.Settings;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Settings;

// The admin of Storefront (SHIP, seeded with Findings off) turns Findings on and off again. The class changes the project, so it has
// the seeded database to itself.
[TestFixture]
public class FindingsSettingTests : SeededAcceptanceTest
{
    [Test]
    public async Task FindingsSetting_WhenTurnedOn_ShouldAddFindingsToTheMenu()
    {
        var settings = new SettingsDraftPage(Page);
        var menuItem = Page.GetByTestId(FindingsTestIds.MenuItem);
        var appName = Page.GetByTestId(FindingsTestIds.SettingsAppName);
        await settings.OpenAsync();
        await Expect(new DesignShell(Page).MenuItem).ToBeVisibleAsync();
        await Expect(menuItem).ToHaveCountAsync(0);

        await Page.GetByTestId(FindingsTestIds.SettingsEnabled).CheckAsync();
        var projectName = await settings.Name.InputValueAsync();
        await Expect(appName).ToHaveValueAsync(projectName);
        (await settings.SaveAsync()).Ok.ShouldBeTrue();

        await Expect(menuItem).ToBeVisibleAsync();
        await Page.ReloadAsync();
        await Expect(appName).ToHaveValueAsync(projectName);

        await Page.GetByTestId(FindingsTestIds.SettingsEnabled).UncheckAsync();
        (await settings.SaveAsync()).Ok.ShouldBeTrue();
        await Expect(menuItem).ToHaveCountAsync(0);
    }
}
