using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Design;

// The viewer's header, note and switch on the seeded Feature SHIP-104 (New, so Proposed; one page and one light/dark pair).
[TestFixture]
public class DesignMockupViewerTests : DesignSeededTest
{
    [Test]
    public async Task Viewer_OnShip104_ShouldShowTheHeaderAndSwitchToPictures()
    {
        await Page.GotoAsync(DesignShell.MockupPath("SHIP", "SHIP-104"));

        await Expect(Page.GetByTestId(DesignTestIds.MockupLabel)).ToContainTextAsync("Proposed");
        await Expect(Page.GetByTestId(DesignTestIds.MockupKey)).ToHaveTextAsync("SHIP-104");
        await Expect(Page.GetByTestId(DesignTestIds.MockupNote)).ToContainTextAsync("Not built yet.");
        await Expect(Page.GetByTestId(DesignTestIds.MockupPageOption)).ToHaveTextAsync(["dashboard.html", "review.html"]);
        await Expect(Page.GetByTestId(DesignTestIds.MockupPicturesOption)).ToContainTextAsync("Pictures 1");

        // The frame call is T1's endpoint, so the page's content is not checked here.
        await Page.GetByTestId(DesignTestIds.MockupPicturesOption).ClickAsync();

        await Expect(Page.GetByTestId(DesignTestIds.Pictures)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignTestIds.MockupFrame)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignTestIds.MockupOpenTab)).ToHaveCountAsync(0);
    }
}
