using Dapper;
using Npgsql;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.Schema;

// The token estimates migration: every project starts in points, and the database refuses an unknown unit and a number
// out of range. The class shares one database, so a test that changes a project does it in a transaction it never commits.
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
        await using var transaction = await connection.BeginTransactionAsync();

        await ProjectEstimates.UseTokensAsync(connection, SeedIds.Projects.Ship);

        (await connection.QueryAsync<Guid>("SELECT id FROM project WHERE estimate_unit = 'tokens'")).ShouldBe([SeedIds.Projects.Ship]);
    }

    [Test]
    public async Task EstimateUnit_WhenUnknown_ShouldBeRefused()
    {
        await using var connection = await _database.OpenAsync();

        var refused = await Should.ThrowAsync<PostgresException>(
            () => connection.ExecuteAsync("UPDATE project SET estimate_unit = 'hours' WHERE id = @project", new { project = SeedIds.Projects.Ship }));

        refused.ConstraintName.ShouldBe("ck_project_estimate_unit");
    }

    [TestCase(0)]
    [TestCase(999_000_000_000_000)]
    public async Task EstimateTokens_WhenAtTheLimit_ShouldBeAccepted(long tokens)
    {
        await using var connection = await _database.OpenAsync();
        var item = await new WorkItemBuilder(SeedIds.Projects.Ship).InsertAsync(connection);

        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = @tokens WHERE id = @item", new { tokens, item });

        (await connection.ExecuteScalarAsync<long>("SELECT estimate_tokens FROM work_item WHERE id = @item", new { item })).ShouldBe(tokens);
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

    [TestCase(-1, 0, 0, "task_context_report_used_k_check")]
    [TestCase(0, -1, 0, "task_context_report_start_k_check")]
    [TestCase(0, 0, -1, "task_context_report_compactions_check")]
    public async Task ContextReport_WhenANumberIsNegative_ShouldBeRefused(int usedK, int startK, int compactions, string constraint)
    {
        await using var connection = await _database.OpenAsync();
        var item = await new WorkItemBuilder(SeedIds.Projects.Ship).InsertAsync(connection);

        var refused = await Should.ThrowAsync<PostgresException>(() => connection.ExecuteAsync(
            """
            INSERT INTO task_context_report (id, work_item_id, used_k, start_k, measured, compactions, reported_at)
            VALUES (@id, @item, @usedK, @startK, true, @compactions, now())
            """,
            new { id = Guid.NewGuid(), item, usedK, startK, compactions }));

        refused.ConstraintName.ShouldBe(constraint);
    }
}
