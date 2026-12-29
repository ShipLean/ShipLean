using System.Net;
using Dapper;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Backlog.Stories;

// POST backlog/items in a project that estimates in tokens. A class of its own: switching the unit changes the database.
[TestFixture]
public class BacklogAddEstimateApiTests : ApiFixture
{
    [Test]
    public async Task Add_WhenTasksHaveEstimates_ShouldStoreEach()
    {
        await using var connection = await OpenDatabaseAsync();
        await ProjectEstimates.UseTokensAsync(connection, SeedIds.Projects.Ship);
        object[] tasks = [new { title = "Estimated first", estimateTokens = 40_000 }, new { title = "Estimated second", estimateTokens = 1_250_000 }];
        var story = new { type = "story", title = "Estimated story", estimateTokens = 600_000, tasks };

        using var response = await Api.PostJsonAsync($"api/projects/{SeedIds.Projects.Ship}/backlog/items", new { items = new[] { story } });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var stored = await connection.QueryAsync<long?>("SELECT estimate_tokens FROM work_item WHERE title LIKE 'Estimated%' ORDER BY number");
        stored.ShouldBe([600_000, 40_000, 1_250_000]);
    }
}
