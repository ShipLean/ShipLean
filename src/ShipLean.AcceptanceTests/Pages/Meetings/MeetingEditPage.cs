using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Meetings;

// One meeting: the summary editor. Slot locators only; the c3 task adds its own locators here.
public sealed class MeetingEditPage(IPage page)
{
    public ILocator SummaryEditor => page.GetByTestId(MeetingsTestIds.SlotMeetingSummaryEditor);
}
