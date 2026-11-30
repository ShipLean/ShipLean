using ShipLean.TestSupport.TestIds;
using ShipLean.TestSupport.TestIds.Meetings;

namespace ShipLean.AcceptanceTests.Pages.Meetings;

// The Meetings list page: the filters and the rows.
public sealed class MeetingsListPage(IPage page)
{
    public ILocator Filters => page.GetByTestId(MeetingsTestIds.SlotMeetingsFilters);

    public ILocator List => page.GetByTestId(MeetingsTestIds.SlotMeetingsList);

    public ILocator Search => page.GetByTestId(MeetingsListTestIds.Search);

    public ILocator Unlinked => page.GetByTestId(MeetingsListTestIds.Unlinked);

    public ILocator Empty => page.GetByTestId(MeetingsListTestIds.Empty);

    public ILocator NoMatch => page.GetByTestId(MeetingsListTestIds.NoMatch);

    public ILocator Rows => page.GetByTestId(MeetingsListTestIds.Row);

    public ILocator RowOf(string title) => Rows.Filter(new() { HasText = title });

    // Each filter change asks the list again: wait for that answer, so the next assertion reads the filtered rows.
    public Task<IResponse> ToggleUnlinkedAsync() =>
        page.RunAndWaitForResponseAsync(() => Unlinked.ClickAsync(), IsListResponse);

    public Task<IResponse> SearchForAsync(string words) =>
        page.RunAndWaitForResponseAsync(() => Search.FillAsync(words), IsListResponse);

    private static bool IsListResponse(IResponse response) =>
        response.Request.Method == "GET" && new Uri(response.Url).AbsolutePath.EndsWith("/meetings", StringComparison.Ordinal);
}
