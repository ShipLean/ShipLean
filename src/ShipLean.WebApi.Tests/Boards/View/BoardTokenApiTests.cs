using Dapper;
using Npgsql;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Taskboard;

namespace ShipLean.WebApi.Tests.Boards.View;

// The level boards and the list of a card's children in a token project (SHIP-177 contract C3).
[TestFixture]
public class BoardTokenApiTests : ApiFixture
{
    [Test]
    public async Task Features_WhenStoriesEstimated_ShouldShowTheSumOnTheCard()
    {
        await using var connection = await TokenProjectAsync();
        var feature = await AddAsync(connection, "feature", column: "col-new");
        await AddAsync(connection, "story", feature, 100_000);
        await AddAsync(connection, "story", feature, 50_000, state: "Closed");

        var board = await Api.BoardAsync(SeedIds.Boards.ShipFeatures);

        var card = board.Cards().Single(c => c.Id == feature);
        card.Tokens.ShouldBe(new TokenEstimateDto(null, 150_000, 100_000, 0, false));
        board.Cards().ShouldAllBe(c => c.Tokens != null && c.Points == null && c.ChildPoints == null && !c.SumWarn);
        board.OpenPoints.ShouldBe(0m);
        board.Lanes.ShouldAllBe(l => l.OpenPoints == 0m && l.Tokens != null);
    }

    [Test]
    public async Task Lanes_WhenProjectInTokens_ShouldTotalWhatIsLeft()
    {
        await using var connection = await TokenProjectAsync();
        await AddAsync(connection, "story", estimate: 100_000, column: "col-new", tag: "tok");
        var summed = await AddAsync(connection, "story", column: "col-new", tag: "tok");
        await AddAsync(connection, "task", summed, 30_000);
        await AddAsync(connection, "task", summed, 20_000, state: "Closed");
        await AddAsync(connection, "task", summed);
        await AddAsync(connection, "story", column: "col-new", tag: "tok");
        await AddAsync(connection, "story", estimate: 500_000, state: "Closed", column: "col-done", tag: "tok");

        var board = await Api.BoardAsync(SeedIds.Boards.ShipStories, "?tag=tok");

        // The closed story is not open work; the unestimated task and the story with nothing are the two missing.
        board.Lane("lane-default").Tokens.ShouldBe(new TokenTotalDto(150_000, 130_000, 2));
        var whole = board.Tokens.ShouldNotBeNull();
        whole.Total.ShouldBe(150_000);
        whole.Left.ShouldBe(130_000);
        whole.Unestimated.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Test]
    public async Task Board_WhenFiltered_ShouldKeepEachCardsWholeSum()
    {
        await using var connection = await TokenProjectAsync();
        var feature = await AddAsync(connection, "feature", column: "col-new", tag: "tok");
        await AddAsync(connection, "story", feature, 40_000);
        await AddAsync(connection, "story", feature, 60_000);

        var board = await Api.BoardAsync(SeedIds.Boards.ShipFeatures, "?tag=tok");

        board.Cards().Single().Tokens.ShouldBe(new TokenEstimateDto(null, 100_000, 100_000, 0, false));
    }

    [Test]
    public async Task Children_WhenProjectInTokens_ShouldGiveEachItsEstimate()
    {
        await using var connection = await TokenProjectAsync();
        var feature = await AddAsync(connection, "feature");
        var story = await AddAsync(connection, "story", feature);
        var task = await AddAsync(connection, "task", story, 60_000);
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 3 WHERE id = @story", new { story });

        var children = await Api.GetAsync<List<ChildSummaryDto>>($"api/work-items/{feature}/children");

        children.Single(c => c.Id == story).Tokens.ShouldBe(new TokenEstimateDto(null, 60_000, 60_000, 0, false));
        children.Single(c => c.Id == task).Tokens.ShouldBe(new TokenEstimateDto(60_000, null, 60_000, 0, false));
        children.ShouldAllBe(c => c.Points == null);
    }

    [Test]
    public async Task Board_WhenProjectInPoints_ShouldSendNoTokens()
    {
        await using var connection = await ProjectAsync("points");
        var board = await Api.BoardAsync(SeedIds.Boards.ShipStories);
        var children = await Api.GetAsync<List<ChildSummaryDto>>($"api/work-items/{SeedIds.WorkItems.Ship101}/children");

        board.Tokens.ShouldBeNull();
        board.OpenPoints.ShouldBeGreaterThan(0m);
        board.Lanes.ShouldAllBe(l => l.Tokens == null);
        board.Cards().ShouldNotBeEmpty();
        board.Cards().ShouldAllBe(c => c.Tokens == null);
        board.Cards().ShouldContain(c => c.Points != null);
        children.ShouldAllBe(c => c.Tokens == null);
        children.ShouldContain(c => c.Points != null);
    }

    private Task<NpgsqlConnection> TokenProjectAsync() => ProjectAsync("tokens");

    private async Task<NpgsqlConnection> ProjectAsync(string unit)
    {
        var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = SeedIds.Projects.Ship });
        return connection;
    }

    private static async Task<Guid> AddAsync(
        NpgsqlConnection connection, string type, Guid? parent = null, long? estimate = null, string? state = null, string? column = null, string? tag = null)
    {
        var builder = new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type);
        if (parent is { } parentId)
        {
            builder.WithParent(parentId);
        }

        if (state is not null)
        {
            builder.WithStateNamed(state);
        }

        if (column is not null)
        {
            builder.WithBoardPosition(column);
        }

        if (tag is not null)
        {
            builder.WithTags(tag);
        }

        var id = await builder.InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = @estimate WHERE id = @id", new { estimate, id });
        return id;
    }
}
