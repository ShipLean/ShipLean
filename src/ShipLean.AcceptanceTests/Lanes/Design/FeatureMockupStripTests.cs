using System.Text.RegularExpressions;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Design;

// The Mock-ups strip on the seeded Feature SHIP-104 (one page, one light/dark pair).
[TestFixture]
public class FeatureMockupStripTests : DesignSeededTest
{
    [Test]
    public async Task Strip_OnShip104_ShouldShowOneScreenAndOnePageAndOpenTheViewer()
    {
        await Page.GotoAsync("/p/SHIP/items/SHIP-104");

        // The seeded design review.html is a design only: it is listed under Designs to review, not counted as a screen mock-up page.
        await Expect(Page.GetByTestId(FeatureTestIds.MockupStripCount)).ToHaveTextAsync("1 screen and 1 page");
        await Expect(Page.GetByTestId(FeatureTestIds.MockupStripScreen).Filter(new() { Visible = true })).ToHaveCountAsync(1);
        await Expect(Page.GetByTestId(FeatureTestIds.MockupStripMore)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.FeatureDesignEntry)).ToContainTextAsync("review.html");

        await Page.GetByTestId(FeatureTestIds.MockupStripOpen).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("/p/SHIP/design/mockups/SHIP-104$"));
        await Expect(Page.GetByTestId(DesignTestIds.MockupPage)).ToBeVisibleAsync();
    }
}
