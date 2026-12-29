using System.Net;
using Dapper;
using Npgsql;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Boards.View;

// Drags between estimate lanes, in both units. They change the board's lanes, so the class has a database of its own.
[TestFixture]
public class BoardTokenDragApiTests : ApiFixture
{
    private const string SixtyThousandLane = """{"id":"lane-60k","name":"60k","colour":null,"kind":"criteria","criteria":{"match":"all","clauses":[{"field":"estimateTokens","op":"=","value":60000}]}}""";

    private const string FivePointLane = """{"id":"lane-5","name":"Five","colour":null,"kind":"criteria","criteria":{"match":"all","clauses":[{"field":"points","op":"=","value":5}]}}""";

    [Test]
    public async Task Drag_WhenProjectInPoints_ShouldKeepTheHiddenEstimate()
    {
        await using var connection = await ProjectAsync("points");
        await SetLanesAsync(connection, """{"id":"lane-p1","name":"P1","colour":null,"kind":"criteria","criteria":{"match":"all","clauses":[{"field":"priority","op":"=","value":1}]}}""",
            """{"id":"lane-none","name":"Unsized","colour":null,"kind":"criteria","criteria":{"match":"all","clauses":[{"field":"estimateTokens","op":"isEmpty","value":null}]}}""");
        var story = await AddAsync(connection, "story", estimate: 60_000, column: "col-new");
        await connection.ExecuteAsync("UPDATE work_item SET priority = 1 WHERE id = @story", new { story });

        // A lane on the hidden estimate takes no drops, so nothing about the card changes.
        await RefusedAsync(story, "lane-none", "be dropped into Unsized");
        (await connection.ExecuteScalarAsync<int>("SELECT priority::int FROM work_item WHERE id = @story", new { story })).ShouldBe(1);

        await DragAsync(story, 1, "lane-default");
        (await connection.ExecuteScalarAsync<int>("SELECT priority::int FROM work_item WHERE id = @story", new { story })).ShouldBe(2);
        (await EstimateAsync(connection, story)).ShouldBe(60_000);
    }

    [Test]
    public async Task Drag_WhenPointsProjectDropsIntoATokenLane_ShouldRefuseIt()
    {
        await using var connection = await ProjectAsync("points");
        await SetLanesAsync(connection, SixtyThousandLane);
        var story = await AddAsync(connection, "story", column: "col-new");

        await RefusedAsync(story, "lane-60k", "This project estimates in story points. Send points.");

        (await EstimateAsync(connection, story)).ShouldBeNull();
    }

    [Test]
    public async Task Drag_WhenTokenProjectLeavesAPointsLane_ShouldKeepTheHiddenPoints()
    {
        await using var connection = await TokenProjectAsync();
        await SetLanesAsync(connection, FivePointLane);
        var story = await AddAsync(connection, "story", column: "col-new");
        await connection.ExecuteAsync("UPDATE work_item SET story_points = 5 WHERE id = @story", new { story });

        await DragAsync(story, 1, "lane-default");

        (await PointsAsync(connection, story)).ShouldBe(5m);
    }

    [Test]
    public async Task Drag_WhenTokenProjectDropsIntoAPointsLane_ShouldRefuseIt()
    {
        await using var connection = await TokenProjectAsync();
        await SetLanesAsync(connection, FivePointLane);
        var story = await AddAsync(connection, "story", column: "col-new");

        await RefusedAsync(story, "lane-5", "This project estimates in tokens. Send an estimate, such as 60k.");

        (await PointsAsync(connection, story)).ShouldBeNull();
    }

    [Test]
    public async Task Drag_WhenProjectInTokens_ShouldWriteAndClearTheEstimateOfTheLane()
    {
        await using var connection = await TokenProjectAsync();
        await SetLanesAsync(connection, SixtyThousandLane);
        var story = await AddAsync(connection, "story", column: "col-new");

        await DragAsync(story, 1, "lane-60k");
        (await EstimateAsync(connection, story)).ShouldBe(60_000);

        await DragAsync(story, 2, "lane-default");
        (await EstimateAsync(connection, story)).ShouldBeNull();
    }

    [Test]
    public async Task Board_WhenProjectInTokens_ShouldTakeNoDropsInAPointsLane()
    {
        await using var connection = await TokenProjectAsync();
        await SetLanesAsync(connection, FivePointLane, SixtyThousandLane);

        var board = await Api.BoardAsync(SeedIds.Boards.ShipStories);

        board.Lane("lane-5").AcceptsDrops.ShouldBeFalse();
        board.Lane("lane-60k").AcceptsDrops.ShouldBeTrue();
    }

    [Test]
    public async Task Board_WhenProjectInPoints_ShouldTakeNoDropsInAnEstimateLane()
    {
        await using var connection = await ProjectAsync("points");
        await SetLanesAsync(connection, FivePointLane, SixtyThousandLane,
            """{"id":"lane-none","name":"Unsized","colour":null,"kind":"criteria","criteria":{"match":"all","clauses":[{"field":"estimateTokens","op":"isEmpty","value":null}]}}""");

        var board = await Api.BoardAsync(SeedIds.Boards.ShipStories);

        board.Lane("lane-60k").AcceptsDrops.ShouldBeFalse();
        board.Lane("lane-none").AcceptsDrops.ShouldBeFalse();
        board.Lane("lane-5").AcceptsDrops.ShouldBeTrue();
    }

    // The tests share a database, so each sets the board's lanes afresh: its own, then the default lane.
    private static Task<int> SetLanesAsync(NpgsqlConnection connection, params string[] lanes)
    {
        const string rest = """{"id":"lane-default","name":"Default lane","colour":null,"kind":"default","criteria":null}""";
        return connection.ExecuteAsync(
            "UPDATE board SET settings = jsonb_set(settings, '{swimlanes}', @lanes::jsonb) WHERE id = @id",
            new { lanes = $"[{string.Join(',', lanes.Append(rest))}]", id = SeedIds.Boards.ShipStories });
    }

    private static Task<long?> EstimateAsync(NpgsqlConnection connection, Guid id)
        => connection.ExecuteScalarAsync<long?>("SELECT estimate_tokens FROM work_item WHERE id = @id", new { id });

    private static Task<decimal?> PointsAsync(NpgsqlConnection connection, Guid id)
        => connection.ExecuteScalarAsync<decimal?>("SELECT story_points FROM work_item WHERE id = @id", new { id });

    private Task<HttpResponseMessage> MoveAsync(Guid itemId, int revision, string laneId)
        => Api.PostJsonAsync(
            $"api/boards/{SeedIds.Boards.ShipStories}/moves", new { itemId, expectedRevision = revision, columnId = "col-new", done = false, laneId });

    private async Task RefusedAsync(Guid itemId, string laneId, string message)
    {
        using var response = await MoveAsync(itemId, 1, laneId);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, body);
        body.ShouldContain(message);
    }

    private async Task DragAsync(Guid itemId, int revision, string laneId)
    {
        using var response = await MoveAsync(itemId, revision, laneId);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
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
