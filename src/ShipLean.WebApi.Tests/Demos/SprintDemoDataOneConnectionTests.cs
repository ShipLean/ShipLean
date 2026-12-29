using Dapper;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Demos.Data;
using ShipLean.Application.Features.Mcp.Backlog;
using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Contracts.Delays;
using ShipLean.Contracts.Views.Timeline;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.WebApi.Tests.Retros;

namespace ShipLean.WebApi.Tests.Demos;

// The demo data with a pool of one connection: the estimates are asked for only after the reader's own is released (SHIP-177).
[TestFixture]
public class SprintDemoDataOneConnectionTests
{
    [TestCase("points", null)]
    [TestCase("tokens", "60k")]
    public async Task Read_WhenPoolHasOneConnection_ShouldAnswer(string unit, string? estimate)
    {
        DapperTypeHandlers.Register();
        await using var database = await ShipLeanDatabase.CloneSeedAsync();
        var single = new NpgsqlConnectionStringBuilder(DatabaseServices.PinUtc(database.ConnectionString)) { MaxPoolSize = 1, Timeout = 2 };
        await using var source = NpgsqlDataSource.Create(single.ConnectionString);
        await using var connection = await database.OpenAsync();
        var sprint = await RetroArrangement.SprintAsync(
            connection, SeedIds.Projects.Ship, "One connection demo", new DateOnly(2040, 2, 6), new DateOnly(2040, 2, 19));
        var story = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("story").WithSprint(sprint).InsertAsync(connection);
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = 60000 WHERE id = @story", new { story });
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = SeedIds.Projects.Ship });
        var reader = new SprintDemoDataReader(source, new BacklogReads(source), new NoTimelines(), new NoDelays(), new TokenEstimates(source));

        var data = await reader.ReadAsync(sprint);

        data.OtherWork.Single().Estimate.ShouldBe(estimate);
    }

    // The sprint has no planned Feature, so no timeline is ever read.
    private sealed class NoTimelines : IFeatureTimelineReads
    {
        public Task<FeatureTimelineViewDto> ReadUtcAsync(Guid projectId, Guid featureId, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class NoDelays : IFeatureDelays
    {
        public Task<IReadOnlyList<FeatureDelays>> ForFeaturesAsync(Guid projectId, IReadOnlyList<Guid> featureIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<FeatureDelays>>([]);

        public Task<IReadOnlyList<FeatureDelays>> ForSprintAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<FeatureDelays>>([]);
    }
}
