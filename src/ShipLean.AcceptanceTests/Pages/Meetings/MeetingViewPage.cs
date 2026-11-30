using ShipLean.TestSupport.TestIds;
using ShipLean.TestSupport.TestIds.Meetings;

namespace ShipLean.AcceptanceTests.Pages.Meetings;

// One meeting: header, summary, attendees and transcript. Slot locators, plus the c2a task's own.
public sealed class MeetingViewPage(IPage page)
{
    public ILocator Header => page.GetByTestId(MeetingsTestIds.SlotMeetingHeader);

    public ILocator Summary => page.GetByTestId(MeetingsTestIds.SlotMeetingSummary);

    public ILocator Attendees => page.GetByTestId(MeetingsTestIds.SlotMeetingAttendees);

    public ILocator Transcript => page.GetByTestId(MeetingsTestIds.SlotMeetingTranscript);

    public ILocator Title => page.GetByTestId(MeetingsViewTestIds.HeaderTitle);

    public ILocator SummaryText => page.GetByTestId(MeetingsViewTestIds.SummaryText);

    public ILocator AttendeeRows => page.GetByTestId(MeetingsViewTestIds.Attendee);

    public ILocator MatchButtons => page.GetByTestId(MeetingsViewTestIds.AttendeeMatch);

    public ILocator MatchOptions => page.GetByTestId(MeetingsViewTestIds.AttendeeOption);

    public ILocator MakeTextButtons => page.GetByTestId(MeetingsViewTestIds.AttendeeMakeText);

    public ILocator MemberAttendees => page.GetByTestId(MeetingsViewTestIds.AttendeeMember);
}
