using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Settings;
using ShipLean.AcceptanceTests.Pages.Sprints;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Settings;

// Joel turns sprints off for Storefront, whose Sprint 24 is running. The class closes it, so it has the seeded database to itself.
[TestFixture]
public class SprintsSwitchTests : SeededAcceptanceTest
{
    [Test]
    public async Task Settings_WhenSprintsUntickedWithARunningSprint_ShouldCloseItSaveAndDropTheTab()
    {
        var settings = new SettingsDraftPage(Page);
        var closing = new SprintEndPrompt(Page);
        var stop = Page.GetByTestId(SettingsTestIds.SprintStop);
        await settings.OpenAsync();

        await Page.GetByTestId(SettingsTestIds.SprintsEnabled).UncheckAsync();
        await Expect(stop).ToContainTextAsync("Sprint 24 is still running");
        await Page.GetByTestId(SettingsTestIds.SprintStopClose).ClickAsync();
        var closed = await closing.ApplyAsync(SeedIds.Sprints.Sprint24);
        closed.Ok.ShouldBeTrue(await closed.TextAsync());
        await Expect(stop).ToHaveCountAsync(0);

        var saved = await settings.SaveAsync();
        saved.Ok.ShouldBeTrue(await saved.TextAsync());

        await Expect(settings.TabGeneral).ToBeVisibleAsync();
        await Expect(settings.TabSprints).ToHaveCountAsync(0);
        await settings.OpenAsync("sprints");
        await Expect(Page).ToHaveURLAsync(Links.ProjectSettings("SHIP", "general"));
        await Expect(Page.GetByTestId(SettingsTestIds.SprintsEnabled)).Not.ToBeCheckedAsync();
    }
}
