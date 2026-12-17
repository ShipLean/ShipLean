using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.AcceptanceTests.Pages.WorkItem;

namespace ShipLean.AcceptanceTests.Lanes.Design;

[TestFixture]
public class MarkMockupTests : DesignSeededTest
{
    private const string Picture = "dashboard-dark.png";

    [Test]
    public async Task Rail_WhenUnmarkingAndMarkingTheSeededPicture_ShouldPersist()
    {
        var rail = new FeatureRailMockups(Page);
        await new WorkItemScreen(Page).OpenAsync("SHIP", "SHIP-104");
        await Expect(rail.Group).ToContainTextAsync(Picture);
        await Expect(rail.Hint).ToBeVisibleAsync();

        await rail.ToggleOf(rail.Group, Picture).ClickAsync();
        await Expect(rail.Images).ToContainTextAsync(Picture);
        await Page.ReloadAsync();
        await Expect(rail.Images).ToContainTextAsync(Picture);

        await rail.ToggleOf(rail.Images, Picture).ClickAsync();
        await Expect(rail.Group).ToContainTextAsync(Picture);
        await Page.ReloadAsync();
        await Expect(rail.Group).ToContainTextAsync(Picture);
        await Expect(rail.ToggleOf(rail.Group, Picture)).ToHaveAttributeAsync("aria-pressed", "true");
    }
}
