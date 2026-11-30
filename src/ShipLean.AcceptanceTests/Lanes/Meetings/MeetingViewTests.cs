using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Meetings;
using ShipLean.AcceptanceTests.Pages.Shell;

namespace ShipLean.AcceptanceTests.Lanes.Meetings;

// The seeded SHIP meeting (SHIP-88): its title, summary and two attendees.
[TestFixture]
public class MeetingViewTests : SeededAcceptanceTest
{
    [Test]
    public async Task MeetingPage_WhenSeededMeetingOpened_ShouldShowTitleSummaryAndTwoAttendees()
    {
        var shell = new ShellFrame(Page);
        var view = new MeetingViewPage(Page);
        await shell.OpenAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));

        await Expect(view.Title).ToHaveTextAsync("Sprint planning");
        await Expect(view.SummaryText).ToContainTextAsync("Checkout v2 goes into the sprint");
        await Expect(view.AttendeeRows).ToHaveCountAsync(2);
    }
}
