using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Meetings;
using ShipLean.AcceptanceTests.Pages.Settings;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Meetings;

// Joel, the admin of Storefront (Meetings is on in the seed), turns Meetings off and on again on the General tab. The side menu follows the save
// without a reload. The class changes the project, so it has the seeded database to itself.
[TestFixture]
public class MeetingsSettingTests : SeededAcceptanceTest
{
    [Test]
    public async Task Setting_WhenAdminTurnsMeetingsOffAndOn_ShouldHideAndShowTheMenuItemWithoutReload()
    {
        var settings = new SettingsDraftPage(Page);
        var meetings = new MeetingsShell(Page);
        var checkbox = Page.GetByTestId(SettingsTestIds.MeetingsEnabled);
        await settings.OpenAsync();
        await Expect(meetings.MenuItem).ToBeVisibleAsync();
        await Expect(checkbox).ToBeCheckedAsync();

        await checkbox.UncheckAsync();
        (await settings.SaveAsync()).Ok.ShouldBeTrue();

        await Expect(meetings.MenuItem).ToHaveCountAsync(0);
        await Expect(checkbox).Not.ToBeCheckedAsync();

        await checkbox.CheckAsync();
        (await settings.SaveAsync()).Ok.ShouldBeTrue();

        await Expect(meetings.MenuItem).ToBeVisibleAsync();
    }
}
