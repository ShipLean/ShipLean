using Dapper;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Links;

// The `link` tool over a meeting: a Related link is one link whichever end makes it, so the second call from the other end adds no row.
[TestFixture]
public class MeetingLinkToolTests : McpFixture
{
    protected override bool WithProbeTools => false;

    private async Task<(Guid Id, string Key)> MeetingAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        await ProjectMeetings.SetEnabledAsync(connection, SeedIds.Projects.Ship);
        return await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Linked by tool").InsertAsync(connection);
    }

    private async Task<(Guid Id, string Key)> FeatureAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("feature").WithTitle("Tool target").InsertAsync(connection);
        return (id, await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }));
    }

    private async Task<int> RowsAsync(Guid first, Guid second)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<int>(
            "SELECT count(*)::int FROM work_item_link WHERE archived_at IS NULL AND link_type = 'related' AND ((source_id = @first AND target_id = @second) OR (source_id = @second AND target_id = @first))",
            new { first, second });
    }

    [Test]
    public async Task Link_WhenMeetingToItemThenItemToMeeting_ShouldKeepOneRow()
    {
        var meeting = await MeetingAsync();
        var feature = await FeatureAsync();
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var first = await CallToolAsync(token, "link", $$"""{"item":"{{meeting.Key}}","to":"{{feature.Key}}"}""");
        var second = await CallToolAsync(token, "link", $$"""{"item":"{{feature.Key}}","to":"{{meeting.Key}}"}""");

        first.IsToolError().ShouldBeFalse(first.ResultText());
        second.IsToolError().ShouldBeFalse(second.ResultText());
        (await RowsAsync(meeting.Id, feature.Id)).ShouldBe(1);
    }

    [Test]
    public async Task Link_WhenItemToMeetingThenMeetingToItem_ShouldKeepOneRow()
    {
        var meeting = await MeetingAsync();
        var feature = await FeatureAsync();
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        (await CallToolAsync(token, "link", $$"""{"item":"{{feature.Key}}","to":"{{meeting.Key}}"}""")).IsToolError().ShouldBeFalse();
        (await CallToolAsync(token, "link", $$"""{"item":"{{meeting.Key}}","to":"{{feature.Key}}"}""")).IsToolError().ShouldBeFalse();

        (await RowsAsync(meeting.Id, feature.Id)).ShouldBe(1);
    }

    [Test]
    public async Task Link_WhenBothEndsLinkAtTheSameTime_ShouldKeepExactlyOneLiveRowEachTime()
    {
        var meeting = await MeetingAsync();
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        for (var attempt = 0; attempt < 20; attempt++)
        {
            var feature = await FeatureAsync();

            var results = await Task.WhenAll(
                CallToolAsync(token, "link", $$"""{"item":"{{meeting.Key}}","to":"{{feature.Key}}"}"""),
                CallToolAsync(token, "link", $$"""{"item":"{{feature.Key}}","to":"{{meeting.Key}}"}"""));

            results.ShouldAllBe(r => !r.IsToolError(), $"attempt {attempt}");
            (await RowsAsync(meeting.Id, feature.Id)).ShouldBe(1, $"attempt {attempt}");
        }
    }
}
