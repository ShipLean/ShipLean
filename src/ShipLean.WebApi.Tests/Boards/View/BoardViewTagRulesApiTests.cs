using Dapper;
using ShipLean.Contracts.Views;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Boards.View;

// How tags are matched and counted, on cards these tests tag themselves with names no other test uses.
[TestFixture]
public class BoardViewTagRulesApiTests : ApiFixture
{
    private static readonly Guid Stories = SeedIds.Boards.ShipStories;

    [Test]
    public async Task StoriesBoard_WhenATagMatchesOnlyAnOlderDoneCard_ShouldShowIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var oldest = await connection.QuerySingleAsync<string>(
            "SELECT key FROM work_item WHERE board_column_id = 'col-done' AND project_id = @p AND type IN ('story', 'bug') ORDER BY state_changed_at, id LIMIT 1",
            new { p = SeedIds.Projects.Ship });
        await connection.ExecuteAsync("UPDATE work_item SET tags = ARRAY['Rules-older']::text[] WHERE key = @key AND project_id = @p", new { key = oldest, p = SeedIds.Projects.Ship });
        (await Api.BoardAsync(Stories)).Cards().ShouldNotContain(c => c.Key == oldest);

        var board = await Api.BoardAsync(Stories, "?tag=rules-older");

        board.Cards().Select(c => c.Key).ShouldBe([oldest]);
        board.Tags.Single(t => t.Name == "Rules-older").Count.ShouldBe(1);
    }

    [Test]
    public async Task StoriesBoard_WhenTagsDifferOnlyByCase_ShouldCountThemAsOne()
    {
        await using var connection = await OpenDatabaseAsync();
        var keys = (await connection.QueryAsync<string>(
            "SELECT key FROM work_item WHERE board_column_id = 'col-new' AND project_id = @p AND type IN ('story', 'bug') ORDER BY key LIMIT 4",
            new { p = SeedIds.Projects.Ship })).ToList();
        await Tag(connection, keys[0], "Rules-case", "rules-case");
        await Tag(connection, keys[1], "rules-case");
        await Tag(connection, keys[2], "rules-case");
        await Tag(connection, keys[3], "Rules-case");

        var board = await Api.BoardAsync(Stories, "?tag=RULES-CASE");

        board.Tags.Where(t => t.Name.Equals("rules-case", StringComparison.OrdinalIgnoreCase)).ShouldBe([new BoardTagDto("rules-case", 4)]);
        board.Cards().Select(c => c.Key).ShouldBe(keys, ignoreOrder: true);
    }

    [Test]
    public async Task StoriesBoard_WhenTagHoldsAnAmpersandAndSlash_ShouldMatchIt()
    {
        await using var connection = await OpenDatabaseAsync();
        var key = await connection.QuerySingleAsync<string>(
            "SELECT key FROM work_item WHERE board_column_id = 'col-new' AND project_id = @p AND type = 'story' ORDER BY key LIMIT 1",
            new { p = SeedIds.Projects.Ship });
        await Tag(connection, key, "R&D/branch:feat/1-x y");

        var board = await Api.BoardAsync(Stories, $"?tag={Uri.EscapeDataString("r&d/branch:feat/1-x Y")}");

        board.Cards().Select(c => c.Key).ShouldBe([key]);
        board.Tags.ShouldContain(new BoardTagDto("R&D/branch:feat/1-x y", 1));
    }

    [Test]
    public async Task StoriesBoard_WhenATagHasOuterSpaces_ShouldCountAndMatchItTrimmed()
    {
        await using var connection = await OpenDatabaseAsync();
        var key = await OtherCardAsync(connection, 0);
        await Tag(connection, key, " rules-pad ");

        var board = await Api.BoardAsync(Stories, "?tag=rules-pad");

        board.Tags.ShouldContain(new BoardTagDto("rules-pad", 1));
        board.Cards().Select(c => c.Key).ShouldBe([key]);
    }

    [Test]
    public async Task StoriesBoard_WhenACardHasOnlyBlankTags_ShouldBeUntaggedInTheCountAndTheFilter()
    {
        await using var connection = await OpenDatabaseAsync();
        var key = await connection.QuerySingleAsync<string>(
            "SELECT key FROM work_item WHERE board_column_id = 'col-new' AND project_id = @p AND type IN ('story', 'bug') AND cardinality(tags) = 0 ORDER BY key DESC LIMIT 1",
            new { p = SeedIds.Projects.Ship });
        var before = await Api.BoardAsync(Stories);
        await Tag(connection, key, " ", "");

        var after = await Api.BoardAsync(Stories);
        var untagged = await Api.BoardAsync(Stories, "?untagged=true");

        after.UntaggedCount.ShouldBe(before.UntaggedCount);
        after.Tags.ShouldBe(before.Tags);
        untagged.Cards().Select(c => c.Key).ShouldContain(key);
    }

    [Test]
    public async Task StoriesBoard_WhenSpellingsTie_ShouldUseTheFirstInOrdinalOrder()
    {
        await using var connection = await OpenDatabaseAsync();
        await Tag(connection, await OtherCardAsync(connection, 1), "rules-tie");
        await Tag(connection, await OtherCardAsync(connection, 2), "Rules-tie");

        var board = await Api.BoardAsync(Stories);

        board.Tags.Where(t => t.Name.Equals("rules-tie", StringComparison.OrdinalIgnoreCase)).ShouldBe([new BoardTagDto("Rules-tie", 2)]);
    }

    private static Task<string> OtherCardAsync(System.Data.Common.DbConnection connection, int offset)
        => connection.QuerySingleAsync<string>(
            "SELECT key FROM work_item WHERE board_column_id <> 'col-done' AND board_column_id IS NOT NULL AND project_id = @p AND type IN ('story', 'bug') ORDER BY key DESC OFFSET @offset LIMIT 1",
            new { p = SeedIds.Projects.Ship, offset });

    private static Task Tag(System.Data.Common.DbConnection connection, string key, params string[] tags)
        => connection.ExecuteAsync("UPDATE work_item SET tags = @tags WHERE key = @key AND project_id = @p", new { tags, key, p = SeedIds.Projects.Ship });
}
