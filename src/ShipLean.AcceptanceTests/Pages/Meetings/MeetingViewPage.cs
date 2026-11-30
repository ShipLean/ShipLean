using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Meetings;

// One meeting: header, summary, attendees and transcript. Slot locators only; the c2a task adds its own locators here.
public sealed class MeetingViewPage(IPage page)
{
    public ILocator Header => page.GetByTestId(MeetingsTestIds.SlotMeetingHeader);

    public ILocator Summary => page.GetByTestId(MeetingsTestIds.SlotMeetingSummary);

    public ILocator Attendees => page.GetByTestId(MeetingsTestIds.SlotMeetingAttendees);

    public ILocator Transcript => page.GetByTestId(MeetingsTestIds.SlotMeetingTranscript);
}
