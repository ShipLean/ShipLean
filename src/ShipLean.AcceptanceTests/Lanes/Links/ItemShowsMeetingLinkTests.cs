using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.ItemLinks;

// A meeting is hidden from the item search, so it is linked by typing its key. The seeded SHIP meeting SHIP-88 is linked to a story
// from the story's Links section, saved with the form, and then shows there with its title and date.
[TestFixture]
public class ItemShowsMeetingLinkTests : SeededAcceptanceTest
{
    [Test]
    public async Task WorkItem_WhenLinkedToMeetingByKey_ShouldShowMeetingInLinks()
    {
        var screen = new WorkItemScreen(Page);
        var links = new LinksPanel(Page);
        await screen.OpenAsync("SHIP", "SHIP-147");

        await links.AddWorkItemLinkAsync("related", "SHIP-88");
        var saved = await screen.SaveAsync(SeedIds.WorkItems.Ship147);

        saved.Ok.ShouldBeTrue();
        var row = links.Rows.Filter(new() { HasText = "Sprint planning" });
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row.GetByTestId(WorkItemTestIds.LinkMeetingAt)).ToHaveTextAsync(new Regex(@"^\w{3} \d{1,2} \w{3}, \d\d:\d\d$"));
        await Expect(row.GetByTestId(WorkItemTestIds.LinkMeeting)).ToHaveAttributeAsync("href", "/p/SHIP/meetings/SHIP-88");
    }
}
