using Dapper;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Fakes.Holidays;
using ShipLean.Application.Features.Sprints;
using ShipLean.Application.Features.Sprints.Metrics;
using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Sprints;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Contracts.Users;
using ShipLean.WebApi.Tests.Boards.Settings;
using ShipLean.WebApi.Tests.Sprints.Api;
using ShipLean.WebApi.Tests.WorkItems.Store;

namespace ShipLean.WebApi.Tests.Sprints.Store;

// The sprint reads and the capacity write with a pool of one connection: none of them may ask for a second one while it
// holds the first (SHIP-3065), in a project that estimates in points or in tokens.
[TestFixture]
public class SprintOneConnectionTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime);

    private ClonedDatabase _database = null!;
    private NpgsqlDataSource _single = null!;
    private Guid _sprint;

    [OneTimeSetUp]
    public async Task CreateDatabase()
    {
        DapperTypeHandlers.Register();
        _database = await ShipLeanDatabase.CloneSeedAsync();
        var single = new NpgsqlConnectionStringBuilder(DatabaseServices.PinUtc(_database.ConnectionString)) { MaxPoolSize = 1, Timeout = 2 };
        _single = NpgsqlDataSource.Create(single.ConnectionString);
        await using var connection = await _database.OpenAsync();
        // With an override, the default velocity of a capacity read never has to be worked out.
        await connection.ExecuteAsync("UPDATE project SET velocity_override = 20 WHERE id = @id", new { id = SeedIds.Projects.Ship });
        _sprint = await SprintAsync(connection, "One connection", Today.AddDays(700));
        await SprintAsync(connection, "One connection next", Today.AddDays(714));
        await new WorkItemBuilder(SeedIds.Projects.Ship).WithType("story").WithSprint(_sprint).InsertAsync(connection);
    }

    [OneTimeTearDown]
    public async Task DropDatabase()
    {
        await _single.DisposeAsync();
        await _database.DisposeAsync();
    }

    [TestCase("points")]
    [TestCase("tokens")]
    public async Task GetCapacity_WhenPoolHasOneConnection_ShouldAnswer(string unit)
    {
        await UseAsync(unit);

        var capacity = await Store().GetCapacityAsync(_sprint);

        capacity.SprintId.ShouldBe(_sprint);
    }

    [Test]
    public async Task PutCapacity_WhenPoolHasOneConnectionAndPoints_ShouldSave()
    {
        await UseAsync("points");

        var capacity = await Store().PutCapacityAsync(_sprint, new SprintCapacityPut([new MemberCapacityPut(SeedIds.Users.Priya, null, null)], 20));

        capacity.TeamTotal.ShouldBeGreaterThan(0m);
    }

    [Test]
    public async Task PutCapacity_WhenPoolHasOneConnectionAndTokens_ShouldRefuse()
    {
        await UseAsync("tokens");

        var refused = await Should.ThrowAsync<ApiException>(() => Store().PutCapacityAsync(_sprint, new SprintCapacityPut([], 30)));

        refused.Message.ShouldBe("This project estimates in tokens, so sprints have no capacity.");
    }

    [TestCase("points")]
    [TestCase("tokens")]
    public async Task GetRollover_WhenPoolHasOneConnection_ShouldAnswer(string unit)
    {
        await UseAsync(unit);

        var rollover = await Store().GetRolloverAsync(_sprint);

        rollover.Items.ShouldHaveSingleItem();
        (rollover.NextSprintTokens is not null).ShouldBe(unit == "tokens");
    }

    [TestCase("points")]
    [TestCase("tokens")]
    public async Task Metrics_WhenPoolHasOneConnection_ShouldAnswer(string unit)
    {
        await UseAsync(unit);

        var metrics = await Metrics(new TokenEstimates(_single)).GetSprintAsync(_sprint);

        (metrics.Tokens is not null).ShouldBe(unit == "tokens");
    }

    // The unit is read before the estimates: a switch back to points in between must not fail the read.
    [Test]
    public async Task Metrics_WhenSwitchedBackToPointsMidRead_ShouldAnswerInPoints()
    {
        await UseAsync("tokens");

        var metrics = await Metrics(new SwitchedBackEstimates()).GetSprintAsync(_sprint);

        metrics.Tokens.ShouldBeNull();
        metrics.WorkingDays.ShouldNotBeEmpty();
    }

    [Test]
    public async Task GetRollover_WhenSwitchedBackToPointsMidRead_ShouldAnswerInPoints()
    {
        await UseAsync("tokens");

        var rollover = await Store(new SwitchedBackEstimates()).GetRolloverAsync(_sprint);

        rollover.NextSprintTokens.ShouldBeNull();
        rollover.Items.ShouldHaveSingleItem().Tokens.ShouldBeNull();
    }

    private SprintStore Store(ITokenEstimates? estimates = null)
    {
        estimates ??= new TokenEstimates(_single);
        return new SprintStore(
            _single, TimeProvider.System, new DiscardingProjectEvents(), new ThrowingWorkItemStore(), new InMemoryPublicHolidays(), Metrics(estimates),
            new SprintCapacityRecompute(_single, TimeProvider.System, new InMemoryPublicHolidays()), new SettableCurrentUser(), estimates);
    }

    private SprintMetrics Metrics(ITokenEstimates estimates) => new(_single, TimeProvider.System, estimates);

    private async Task UseAsync(string unit)
    {
        await using var connection = await _database.OpenAsync();
        await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = SeedIds.Projects.Ship });
    }

    private static async Task<Guid> SprintAsync(NpgsqlConnection connection, string name, DateOnly start)
    {
        var id = Guid.NewGuid();
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@id, @project, @name, @start, @end)",
            new { id, project = SeedIds.Projects.Ship, name, start, end = start.AddDays(13) });
        return id;
    }

    // What TokenEstimates says once the project is back on points.
    private sealed class SwitchedBackEstimates : ITokenEstimates
    {
        public Task<IReadOnlyDictionary<Guid, TokenEstimateDto>?> ForAsync(Guid projectId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, TokenEstimateDto>?>(null);

        public Task<Contracts.Projects.EstimateUnit> UnitAsync(Guid projectId, CancellationToken cancellationToken = default)
            => Task.FromResult(Contracts.Projects.EstimateUnit.Tokens);
    }
}
