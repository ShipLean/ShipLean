using ShipLean.AcceptanceTests.Pages.Feature;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Design;

[TestFixture]
public class AttachMockupTests : DesignSeededTest
{
    [Test]
    public async Task Attach_WhenTickOn_ShouldStoreTheFileMarked()
    {
        const string name = "attach-tick-shot.png";
        var rail = new AttachmentsRailPanel(Page);
        await new WorkItemScreen(Page).OpenAsync("SHIP", "SHIP-104");

        await rail.DropInput.SetInputFilesAsync(new FilePayload
        {
            Name = name,
            MimeType = "image/png",
            Buffer = System.Text.Encoding.UTF8.GetBytes($"content of {name}"),
        });
        var tick = Page.GetByTestId(FeatureTestIds.DropMockupTick);
        await Expect(tick).Not.ToBeCheckedAsync();
        await tick.CheckAsync();
        await rail.DropUpload.ClickAsync();

        await Expect(rail.DropOverlay).ToHaveCountAsync(0);
        await Expect(rail.Rail.GetByTestId(FeatureTestIds.RailGroupMockup)).ToContainTextAsync(name);

        // Archive it, to leave the seed as it was.
        await rail.RemoveOf(name).ClickAsync();
        await Expect(rail.Rail).Not.ToContainTextAsync(name);
    }
}
