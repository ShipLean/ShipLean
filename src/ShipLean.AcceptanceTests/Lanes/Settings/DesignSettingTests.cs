using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.AcceptanceTests.Pages.Settings;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Settings;

// Joel, the admin of Storefront (SHIP, seeded with Design on), turns Design off and back on. The class changes the
// project, so it has the seeded database to itself, and it ends with Design on as seeded.
[TestFixture]
public class DesignSettingTests : SeededAcceptanceTest
{
    [Test]
    public async Task Design_WhenAdminTurnsItOff_ShouldHideTheMenuItem()
    {
        var settings = new SettingsDraftPage(Page);
        var design = new DesignShell(Page);
        var checkbox = Page.GetByTestId(SettingsTestIds.DesignEnabled);
        await settings.OpenAsync();
        await Expect(design.MenuItem).ToBeVisibleAsync();
        await Expect(checkbox).ToBeCheckedAsync();

        await checkbox.UncheckAsync();
        (await settings.SaveAsync()).Ok.ShouldBeTrue();
        await Expect(design.MenuItem).ToHaveCountAsync(0);

        await checkbox.CheckAsync();
        (await settings.SaveAsync()).Ok.ShouldBeTrue();
        await Expect(design.MenuItem).ToBeVisibleAsync();
    }
}
