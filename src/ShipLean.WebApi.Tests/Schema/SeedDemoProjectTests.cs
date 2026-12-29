using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using ShipLean.Contracts.Views.InspectionMetrics;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Schema;

// db/seed/0020_ship_repository.sql and db/seed/0021_ship_finished_work.sql: SHIP, the project a demo records, has a public repository
// and no agent connection, and its finished work shows on Inspection's lead time and quality in the default range.
[TestFixture]
public class SeedDemoProjectTests : ApiFixture
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    [Test]
    public async Task Seed_WhenLoaded_ShouldGiveShipAPublicRepositoryAndNoConnection()
    {
        await using var connection = await OpenDatabaseAsync();

        var ship = await connection.QuerySingleAsync<(string? RepoUrl, string? Branch, Guid? Connection)>(
            "SELECT repo_url, repo_base_branch, agent_connection_id FROM project WHERE id = @id", new { id = SeedIds.Projects.Ship });
        var connections = await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM agent_connection");

        ship.ShouldBe(("https://github.com/ShipLean/ShipLean", "main", null));
        connections.ShouldBe(0);
    }

    [Test]
    public async Task LeadTime_WhenReadOnTheSeed_ShouldCountFinishedTasksOfThreeFeatures()
    {
        var view = await ReadAsync("?cut=feature");

        view.Periods.Select(period => period.Name).ShouldBe(["Sprint 19", "Sprint 20", "Sprint 21", "Sprint 22", "Sprint 23", "Sprint 24"]);
        view.Periods.Select(period => period.Dots.Count).ShouldBe([0, 2, 2, 2, 2, 5]);
        view.Cuts!.Select(row => row.Key).Order().ShouldBe(["SHIP-101", "SHIP-102", "SHIP-103", "SHIP-104"]);
        view.Coverage.WithCommitTime.ShouldBe(13);
        view.LeftOut.ShouldBeEmpty();
    }

    [Test]
    public async Task Quality_WhenReadOnTheSeed_ShouldCountBugsAndMergedPullRequests()
    {
        var view = await ReadAsync(string.Empty);

        view.Bugs!.Select(bug => (bug.Key, bug.CausedByKey)).ShouldBe(
        [
            ("SHIP-61", "SHIP-55"), ("SHIP-62", "SHIP-53"), ("SHIP-63", "SHIP-58"),
            ("SHIP-64", "SHIP-59"), ("SHIP-65", "SHIP-60"), ("SHIP-66", "SHIP-180"),
        ]);
        (view.Quality!.Escaping, view.Quality.FoundBeforeRelease, view.Quality.MergedPrs).ShouldBe((5, 1, 13));
        view.Periods.Select(period => period.Quality!.MergedPrs).ShouldBe([null, 2, 2, 2, 2, 5]);
        view.Periods.Select(period => period.Quality!.Escaping).ShouldBe([0, 1, 1, 1, 1, 1]);
    }

    private async Task<InspectionMetricsViewDto> ReadAsync(string query)
    {
        using var response = await Api.GetAsync($"api/projects/{SeedIds.Projects.Ship}/inspection-metrics{query}");
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonSerializer.Deserialize<InspectionMetricsViewDto>(text, Wire)!;
    }
}
