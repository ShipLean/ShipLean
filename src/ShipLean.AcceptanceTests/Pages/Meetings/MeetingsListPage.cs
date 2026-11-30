using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Meetings;

// The Meetings list page. Slot locators only; the c1 task adds its own locators here.
public sealed class MeetingsListPage(IPage page)
{
    public ILocator Filters => page.GetByTestId(MeetingsTestIds.SlotMeetingsFilters);

    public ILocator List => page.GetByTestId(MeetingsTestIds.SlotMeetingsList);
}
