using Dapper;
using Npgsql;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.Schema;

// The token estimates migration: every project starts in points, and the database refuses a number below zero.
[TestFixture]
public class EstimatesMigrationTests
{
    private FreshDatabase _database = null!;

    [OneTimeSetUp]
    public async Task SetUp() => _database = await FreshDatabase.CreateAsync();

    [OneTimeTearDown]
    public async Task TearDown() => await _database.DisposeAsync();

    [Test]
    public async Task Migrate_WhenApplied_ShouldGiveEveryProjectThePointsUnit()
    {
        await using var connection = await _database.OpenAsync();

        var units = (await connection.QueryAsync<string>("SELECT estimate_unit FROM project")).ToArray();

        units.ShouldNotBeEmpty();
        units.ShouldAllBe(unit => unit == "points");
    }

    [Test]
    public async Task UseTokens_WhenArranged_ShouldSwitchOnlyThatProject()
    {
        await using var connection = await _database.OpenAsync();

        await ProjectEstimates.UseTokensAsync(connection, SeedIds.Projects.Ship);

        (await connection.QueryAsync<Guid>("SELECT id FROM project WHERE estimate_unit = 'tokens'")).ShouldBe([SeedIds.Projects.Ship]);
    }

    [TestCase(-1)]
    [TestCase(999_000_000_000_001)]
    public async Task EstimateTokens_WhenOutOfRange_ShouldBeRefused(long tokens)
    {
        await using var connection = await _database.OpenAsync();
        var item = await new WorkItemBuilder(SeedIds.Projects.Ship).InsertAsync(connection);

        var refused = await Should.ThrowAsync<PostgresException>(
            () => connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = @tokens WHERE id = @item", new { tokens, item }));

        refused.ConstraintName.ShouldBe("ck_work_item_estimate_tokens");
    }
}
