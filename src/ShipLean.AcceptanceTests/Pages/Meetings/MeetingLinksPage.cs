using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Meetings;

// One meeting: links and attachments. Slot locators only; the c2b task adds its own locators here.
public sealed class MeetingLinksPage(IPage page)
{
    public ILocator Links => page.GetByTestId(MeetingsTestIds.SlotMeetingLinksPanel);

    public ILocator Attachments => page.GetByTestId(MeetingsTestIds.SlotMeetingAttachments);
}
