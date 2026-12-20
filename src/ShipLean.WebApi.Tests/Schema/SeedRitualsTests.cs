using Dapper;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;

namespace ShipLean.WebApi.Tests.Schema;

// db/seed/0018_ship_rituals.sql: Rituals on for SHIP only, two rituals, the nightly one with two missed runs, and no connection or session.
[TestFixture]
public class SeedRitualsTests
{
    private FreshDatabase _database = null!;

    [OneTimeSetUp]
    public async Task SetUp() => _database = await FreshDatabase.CreateAsync();

    [OneTimeTearDown]
    public async Task TearDown() => await _database.DisposeAsync();

    [Test]
    public async Task Seed_WhenLoaded_ShouldTurnRitualsOnForShipOnly()
    {
        await using var connection = await _database.OpenAsync();

        var on = (await connection.QueryAsync<string>("SELECT key FROM project WHERE rituals_enabled ORDER BY key")).ToArray();

        on.ShouldBe(["SHIP"]);
    }

    [Test]
    public async Task Seed_WhenLoaded_ShouldGiveShipTwoRitualsAndNoConnectionOrSession()
    {
        await using var connection = await _database.OpenAsync();

        var rituals = (await connection.QueryAsync<Guid>("SELECT id FROM ritual WHERE project_id = @ship ORDER BY id", new { ship = SeedIds.Projects.Ship })).ToArray();
        var sessions = await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM agent_session WHERE ritual_id IS NOT NULL");
        var shipConnection = await connection.ExecuteScalarAsync<Guid?>("SELECT agent_connection_id FROM project WHERE id = @ship", new { ship = SeedIds.Projects.Ship });

        rituals.ShouldBe([SeedIds.Rituals.RitualNightly, SeedIds.Rituals.RitualLongName]);
        (sessions, shipConnection).ShouldBe((0, null));
    }

    [Test]
    public async Task Seed_WhenLoaded_ShouldGiveNightlyTwoMissedRunsWithTheNewerNamed()
    {
        await using var connection = await _database.OpenAsync();

        var runs = (await connection.QueryAsync<(Guid Id, string Outcome, string Reason)>(
            "SELECT id, outcome, reason FROM ritual_run WHERE ritual_id = @ritual ORDER BY scheduled_for DESC", new { ritual = SeedIds.Rituals.RitualNightly })).ToArray();

        runs.Length.ShouldBe(2);
        runs.ShouldAllBe(r => r.Outcome == "skipped" && r.Reason == "missed");
        runs[0].Id.ShouldBe(SeedIds.Rituals.RitualRunMissed);
    }

    [Test]
    public async Task Seed_WhenLoaded_ShouldGiveTheLongNameRitualANameOverEightyCharactersAndNoRuns()
    {
        await using var connection = await _database.OpenAsync();

        var name = await connection.ExecuteScalarAsync<string>("SELECT name FROM ritual WHERE id = @id", new { id = SeedIds.Rituals.RitualLongName });
        var runs = await connection.ExecuteScalarAsync<int>("SELECT count(*) FROM ritual_run WHERE ritual_id = @id", new { id = SeedIds.Rituals.RitualLongName });

        name!.Length.ShouldBeGreaterThan(80);
        runs.ShouldBe(0);
    }
}
