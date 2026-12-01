using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Meetings;
using ShipLean.AcceptanceTests.Pages.Shell;

namespace ShipLean.AcceptanceTests.Lanes.Meetings;

// Matching a text attendee to a member and back to text, each step saved by the real Update.
[TestFixture]
public class MeetingAttendeeResolveTests : SeededAcceptanceTest
{
    [Test]
    public async Task Attendee_WhenTextMatchedToMemberAndMadeTextAgain_ShouldFollowEachStep()
    {
        var shell = new ShellFrame(Page);
        var view = new MeetingViewPage(Page);
        await shell.OpenAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));
        await Expect(view.MemberAttendees).ToHaveCountAsync(1);

        await view.MatchButtons.ClickAsync();
        await Page.RunAndWaitForResponseAsync(
            async () => await view.MatchOptions.First.ClickAsync(),
            response => response.Request.Method == "PATCH");
        await Expect(view.MemberAttendees).ToHaveCountAsync(2);

        await Page.RunAndWaitForResponseAsync(
            async () => await view.MakeTextButtons.Last.ClickAsync(),
            response => response.Request.Method == "PATCH");
        await Expect(view.MemberAttendees).ToHaveCountAsync(1);
        await Expect(view.MatchButtons).ToHaveCountAsync(1);
    }
}
