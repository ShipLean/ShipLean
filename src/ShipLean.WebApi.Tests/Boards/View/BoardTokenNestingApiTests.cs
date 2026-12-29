using Dapper;
using Npgsql;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Boards.View;

// A Feature nested under a Feature is a card of its own, and counts once in a total (SHIP-177 D21). The class changes the
// Features board's lanes, so it has a database of its own; its tests share it, so each has a tag and reads the board total
// before and after.
[TestFixture]
public class BoardTokenNestingApiTests : ApiFixture
{
    [Test]
    public async Task Totals_WhenFeaturesNestInOneLane_ShouldCountTheWorkOnce()
    {
        await using var connection = await TokenProjectAsync();
        var before = await BoardTotalAsync();
        var top = await AddAsync(connection, "feature", tag: "once");
        // Hidden from the lane: the one below it must still find the ancestor that is counted.
        var middle = await AddAsync(connection, "feature", top);
        var bottom = await AddAsync(connection, "feature", middle, tag: "once");
        await AddAsync(connection, "story", bottom, 100_000);

        var board = await Api.BoardAsync(SeedIds.Boards.ShipFeatures, "?tag=once");

        board.Lane("lane-default").Tokens.ShouldBe(new TokenTotalDto(100_000, 100_000, 0));
        (await BoardTotalAsync() - before).ShouldBe(100_000);
    }

    [Test]
    public async Task Totals_WhenNestedFeatureIsInAnotherLane_ShouldCountItThereAndOnceOnTheBoard()
    {
        await using var connection = await TokenProjectAsync();
        var before = await BoardTotalAsync();
        var parent = await AddAsync(connection, "feature", tag: "apart");
        var nested = await AddAsync(connection, "feature", parent, tag: "apart");
        await connection.ExecuteAsync("UPDATE work_item SET priority = 1 WHERE id = @nested", new { nested });
        await AddAsync(connection, "story", nested, 100_000);

        var board = await Api.BoardAsync(SeedIds.Boards.ShipFeatures, "?tag=apart");

        board.Lane("lane-default").Tokens.ShouldNotBeNull().Total.ShouldBe(100_000);
        board.Lane("lane-p1").Tokens.ShouldNotBeNull().Total.ShouldBe(100_000);
        (await BoardTotalAsync() - before).ShouldBe(100_000);
    }

    [TestCase("Closed", "closed")]
    [TestCase(null, null)]
    public async Task Totals_WhenParentIsNotCounted_ShouldCountTheNestedFeature(string? parentState, string? parentTag)
    {
        await using var connection = await TokenProjectAsync();
        var tag = $"alone-{parentState}";
        var parent = await AddAsync(connection, "feature", state: parentState, tag: parentTag is null ? null : tag);
        var nested = await AddAsync(connection, "feature", parent, tag: tag);
        await AddAsync(connection, "story", nested, 100_000);

        var board = await Api.BoardAsync(SeedIds.Boards.ShipFeatures, $"?tag={tag}");

        board.Lane("lane-default").Tokens.ShouldBe(new TokenTotalDto(100_000, 100_000, 0));
    }

    private async Task<long> BoardTotalAsync()
        => (await Api.BoardAsync(SeedIds.Boards.ShipFeatures)).Tokens.ShouldNotBeNull().Total;

    private async Task<NpgsqlConnection> TokenProjectAsync()
    {
        var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = 'tokens' WHERE id = @id", new { id = SeedIds.Projects.Ship });
        const string lanes = """
            [{"id":"lane-p1","name":"P1","colour":null,"kind":"criteria","criteria":{"match":"all","clauses":[{"field":"priority","op":"=","value":1}]}},
             {"id":"lane-default","name":"Default lane","colour":null,"kind":"default","criteria":null}]
            """;
        await connection.ExecuteAsync(
            "UPDATE board SET settings = jsonb_set(settings, '{swimlanes}', @lanes::jsonb) WHERE id = @id", new { lanes, id = SeedIds.Boards.ShipFeatures });
        return connection;
    }

    private static async Task<Guid> AddAsync(
        NpgsqlConnection connection, string type, Guid? parent = null, long? estimate = null, string? state = null, string? tag = null)
    {
        var builder = new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type).WithBoardPosition("col-new");
        if (parent is { } parentId)
        {
            builder.WithParent(parentId);
        }

        if (state is not null)
        {
            builder.WithStateNamed(state);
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
