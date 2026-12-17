using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Design;

[TestFixture]
public class DesignMockupsListTests : DesignSeededTest
{
    [Test]
    public async Task List_OnShip_ShouldShowShip104AsProposedAndOpenItsViewer()
    {
        await Page.GotoAsync(DesignShell.MockupsPath("SHIP"));

        var row = Page.GetByTestId(DesignTestIds.ListRow).Filter(new() { Has = Page.GetByTestId(DesignTestIds.ListRowKey).Filter(new() { HasTextString = "SHIP-104" }) });
        await Assertions.Expect(row.GetByTestId(DesignTestIds.ListRowLabel)).ToHaveTextAsync("Proposed");

        await row.GetByTestId(DesignTestIds.ListRowTitle).ClickAsync();

        await Assertions.Expect(Page.GetByTestId(DesignTestIds.MockupPage)).ToBeVisibleAsync();
        Page.Url.ShouldContain("/design/mockups/SHIP-104");
    }
}
