using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Meetings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.TestIds.Meetings;

namespace ShipLean.AcceptanceTests.Lanes.Meetings;

// The Meetings list on the seed: the seeded meeting (Sprint planning, linked), plus the ones a test builds.
[TestFixture]
public class MeetingsListTests : SeededAcceptanceTest
{
    private const string SeededTitle = "Sprint planning";

    [Test]
    public async Task List_WhenOpened_ShouldShowTheSeededMeetingWithItsAttendees()
    {
        var list = await OpenAsync();

        var row = list.RowOf(SeededTitle);
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row.GetByTestId(MeetingsListTestIds.RowAttendee)).ToHaveCountAsync(2);
    }

    [Test]
    public async Task UnlinkedFilter_WhenOn_ShouldHideTheLinkedMeetingAndShowOneWithNoLinks()
    {
        var title = $"Unprocessed {Guid.NewGuid():N}";
        await InsertAsync(new MeetingBuilder(SeedIds.Projects.Ship).WithTitle(title));
        var list = await OpenAsync();
        await Expect(list.RowOf(title)).ToHaveCountAsync(1);

        await list.ToggleUnlinkedAsync();

        await Expect(list.RowOf(title)).ToHaveCountAsync(1);
        await Expect(list.RowOf(SeededTitle)).ToHaveCountAsync(0);
    }

    [Test]
    public async Task Search_WhenAWordFromASummaryIsTyped_ShouldFindItsMeeting()
    {
        var list = await OpenAsync();

        await list.SearchForAsync("sandbox keys");

        await Expect(list.RowOf(SeededTitle)).ToHaveCountAsync(1);
        await Expect(list.Rows).ToHaveCountAsync(1);
    }

    [Test]
    public async Task Search_WhenNothingMatches_ShouldShowTheEmptyState()
    {
        var list = await OpenAsync();

        await list.SearchForAsync($"nomatch{Guid.NewGuid():N}");

        await Expect(list.NoMatch).ToBeVisibleAsync();
        await Expect(list.Rows).ToHaveCountAsync(0);
    }

    private async Task<MeetingsListPage> OpenAsync()
    {
        await Page.GotoAsync(MeetingsShell.ListPath("SHIP"));
        var list = new MeetingsListPage(Page);
        await Expect(list.RowOf(SeededTitle)).ToBeVisibleAsync();
        return list;
    }

    private async Task InsertAsync(MeetingBuilder builder)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await builder.InsertAsync(connection);
    }
}
