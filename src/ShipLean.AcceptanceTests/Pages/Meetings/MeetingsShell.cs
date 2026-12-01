using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Meetings;

// The Meetings shell: the side menu item, the two pages and the turned-off message. Wave-1 page objects each own a slot.
public sealed class MeetingsShell(IPage page)
{
    public ILocator MenuItem => page.GetByTestId(MeetingsTestIds.MenuItem);

    public ILocator ListPage => page.GetByTestId(MeetingsTestIds.MeetingsPage);

    public ILocator MeetingPage => page.GetByTestId(MeetingsTestIds.MeetingPage);

    public ILocator Disabled => page.GetByTestId(MeetingsTestIds.Disabled);

    public static string ListPath(string projectKey) => $"/p/{projectKey}/meetings";

    public static string MeetingPath(string projectKey, string meetingKey) => $"/p/{projectKey}/meetings/{meetingKey}";
}
