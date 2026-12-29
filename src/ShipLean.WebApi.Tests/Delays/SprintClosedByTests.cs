using System.Net;
using Dapper;
using ShipLean.Contracts.Sprints;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Delays;

[TestFixture]
public class SprintClosedByTests : ApiFixture
{
    [Test]
    public async Task CloseSprint_WhenAPersonCloses_ShouldStoreWhoAndWhen()
    {
        await using var connection = await OpenDatabaseAsync();
        var (sprintId, first, second) = await SprintRolloverSupport.ArrangeEndedSprintAsync(connection, "Closed by sprint");
        var before = TimeProvider.System.GetUtcNow().AddSeconds(-1);

        using var response = await Api.PostJsonAsync($"api/sprints/{sprintId}/rollover", new RolloverRequest([new RolloverMove(first, null), new RolloverMove(second, null)]));

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await connection.ExecuteScalarAsync<Guid?>("SELECT closed_by FROM sprint WHERE id = @sprintId", new { sprintId })).ShouldBe(SeedIds.Users.Joel);
        var closedAt = await connection.ExecuteScalarAsync<DateTime>("SELECT closed_at FROM sprint WHERE id = @sprintId", new { sprintId });
        new DateTimeOffset(closedAt, TimeSpan.Zero).ShouldBeInRange(before, TimeProvider.System.GetUtcNow().AddSeconds(1));
    }
}
