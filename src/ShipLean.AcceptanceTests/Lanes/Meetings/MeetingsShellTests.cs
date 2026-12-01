using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Meetings;
using ShipLean.AcceptanceTests.Pages.Shell;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Meetings;

// The Meetings shell on the seed (Meetings is on for SHIP and off for PAY). Shell test ids only: no test here reads a
// meeting, so none needs the endpoints to answer.
[TestFixture]
public class MeetingsShellTests : SeededAcceptanceTest
{
    [Test]
    public async Task MenuItem_WhenProjectHasMeetingsOn_ShouldShowAndOpenTheListPage()
    {
        var shell = new ShellFrame(Page);
        var meetings = new MeetingsShell(Page);
        await shell.OpenAsync(ShellFrame.BacklogPath("SHIP"));

        await Expect(meetings.MenuItem).ToBeVisibleAsync();
        await meetings.MenuItem.ClickAsync();

        await Expect(meetings.ListPage).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(MeetingsTestIds.SlotMeetingsFilters)).ToBeAttachedAsync();
        await Expect(Page.GetByTestId(MeetingsTestIds.SlotMeetingsList)).ToBeAttachedAsync();
        Page.Url.ShouldEndWith(MeetingsShell.ListPath("SHIP"));
    }

    [Test]
    public async Task MenuItem_WhenProjectHasMeetingsOff_ShouldBeAbsent()
    {
        var shell = new ShellFrame(Page);
        var meetings = new MeetingsShell(Page);
        await shell.OpenAsync(ShellFrame.BacklogPath("PAY"));

        await Expect(shell.NavRetrospectives).ToBeVisibleAsync();

        await Expect(meetings.MenuItem).ToHaveCountAsync(0);
    }

    [Test]
    public async Task MeetingPage_WhenOpenedByKey_ShouldRenderEverySlot()
    {
        var shell = new ShellFrame(Page);
        var meetings = new MeetingsShell(Page);
        await shell.OpenAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));

        await Expect(meetings.MeetingPage).ToBeVisibleAsync();
        foreach (var slot in new[]
        {
            MeetingsTestIds.SlotMeetingHeader, MeetingsTestIds.SlotMeetingSummary, MeetingsTestIds.SlotMeetingSummaryEditor,
            MeetingsTestIds.SlotMeetingAttendees, MeetingsTestIds.SlotMeetingLinksPanel, MeetingsTestIds.SlotMeetingAttachments,
            MeetingsTestIds.SlotMeetingTranscript,
        })
        {
            await Expect(Page.GetByTestId(slot)).ToBeAttachedAsync();
        }
    }
}
