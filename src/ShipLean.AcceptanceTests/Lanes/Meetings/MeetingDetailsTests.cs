using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Meetings;
using ShipLean.AcceptanceTests.Pages.Shell;

namespace ShipLean.AcceptanceTests.Lanes.Meetings;

// The header's Edit details dialog on the seeded meeting (SHIP-88), saved by the real Update and read back after a reload.
[TestFixture]
public class MeetingDetailsTests : SeededAcceptanceTest
{
    [Test]
    public async Task EditDetails_WhenTitleStartDurationAndSourceAreChanged_ShouldShowThemAfterReload()
    {
        var shell = new ShellFrame(Page);
        var view = new MeetingViewPage(Page);
        await shell.OpenAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));
        await Expect(view.BackLink).ToHaveAttributeAsync("href", "/p/SHIP/meetings");

        await view.EditDetails.ClickAsync();
        await view.DetailsTitle.FillAsync("Sprint planning, moved");
        await view.DetailsDate.FillAsync("2026-11-18");
        await view.DetailsTime.FillAsync("16:20");
        await view.DetailsDuration.FillAsync("75");
        await view.DetailsSource.SelectOptionAsync("other");
        var saved = await Page.RunAndWaitForResponseAsync(
            async () => await view.DetailsSave.ClickAsync(),
            response => response.Request.Method == "PATCH");
        saved.Status.ShouldBe(200);
        await Expect(view.DetailsDialog).ToHaveCountAsync(0);

        await Page.ReloadAsync();
        await Expect(view.Title).ToHaveTextAsync("Sprint planning, moved");
        await Expect(view.HeaderDate).ToHaveTextAsync("Wed 18 Nov 2026");
        await Expect(view.HeaderTime).ToHaveTextAsync(", 16:20–17:35");
        await Expect(view.HeaderDuration).ToHaveTextAsync("75 min");
        await Expect(view.HeaderSource).ToHaveTextAsync("Other");
        await view.EditDetails.ClickAsync();
        await Expect(view.DetailsDate).ToHaveValueAsync("2026-11-18");
        await Expect(view.DetailsTime).ToHaveValueAsync("16:20");
    }

    [Test]
    public async Task EditDetails_WhenTheExternalIdIsSet_ShouldShowItInTheHeaderAfterReload()
    {
        var shell = new ShellFrame(Page);
        var view = new MeetingViewPage(Page);
        await shell.OpenAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));

        await view.EditDetails.ClickAsync();
        await view.DetailsExternalId.FillAsync("rec-41b9e0");
        var saved = await Page.RunAndWaitForResponseAsync(
            async () => await view.DetailsSave.ClickAsync(),
            response => response.Request.Method == "PATCH");
        saved.Status.ShouldBe(200);
        await Expect(view.DetailsDialog).ToHaveCountAsync(0);

        await Page.ReloadAsync();
        await Expect(view.HeaderExternalId).ToHaveTextAsync("rec-41b9e0");
        await view.EditDetails.ClickAsync();
        await Expect(view.DetailsExternalId).ToHaveValueAsync("rec-41b9e0");
    }

    [Test]
    public async Task EditDetails_WhenAPlaudFileIdIsSet_ShouldLinkTheRecordingAfterReload()
    {
        var shell = new ShellFrame(Page);
        var view = new MeetingViewPage(Page);
        await shell.OpenAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));

        await view.EditDetails.ClickAsync();
        await view.DetailsSource.SelectOptionAsync("plaud");
        await view.DetailsExternalId.FillAsync("f_01a2c4e6");
        var saved = await Page.RunAndWaitForResponseAsync(
            async () => await view.DetailsSave.ClickAsync(),
            response => response.Request.Method == "PATCH");
        saved.Status.ShouldBe(200);

        await Page.ReloadAsync();
        await Expect(view.HeaderSource).ToHaveTextAsync("Plaud");
        await Expect(view.HeaderExternalLink).ToHaveTextAsync("Open in Plaud ↗");
        await Expect(view.HeaderExternalLink).ToHaveAttributeAsync("href", "https://web.plaud.ai/file/01a2c4e6");
    }
}
