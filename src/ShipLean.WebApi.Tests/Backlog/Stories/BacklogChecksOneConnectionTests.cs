using Dapper;
using Npgsql;
using ShipLean.Application.Criteria;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Mcp.Backlog;
using ShipLean.Application.Features.Sprints;
using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Application.Features.WorkItems.Reads.Tree;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Contracts.Users;

namespace ShipLean.WebApi.Tests.Backlog.Stories;

// The backlog's checks with a pool of one connection, in both units: what counts as not estimated follows the project's unit,
// and the estimates are never asked for while the stack read still holds its connection.
[TestFixture]
public class BacklogChecksOneConnectionTests
{
    private ClonedDatabase _database = null!;
    private NpgsqlDataSource _single = null!;
    private Guid _pointed;
    private Guid _tokened;
    private Guid _summed;

    [OneTimeSetUp]
    public async Task CreateDatabase()
    {
        DapperTypeHandlers.Register();
        _database = await ShipLeanDatabase.CloneSeedAsync();
        var single = new NpgsqlConnectionStringBuilder(DatabaseServices.PinUtc(_database.ConnectionString)) { MaxPoolSize = 1, Timeout = 2 };
        _single = NpgsqlDataSource.Create(single.ConnectionString);
        await using var connection = await _database.OpenAsync();
        _pointed = await InsertAsync(connection, b => b.WithPoints(3));
        _tokened = await InsertAsync(connection, b => b);
        _summed = await InsertAsync(connection, b => b);
        var task = await InsertAsync(connection, b => b.WithType("task").WithParent(_summed));
        await connection.ExecuteAsync("UPDATE work_item SET estimate_tokens = 40000 WHERE id = ANY(@ids)", new { ids = new[] { _tokened, task } });
    }

    [OneTimeTearDown]
    public async Task DropDatabase()
    {
        await _single.DisposeAsync();
        await _database.DisposeAsync();
    }

    [TestCase("points")]
    [TestCase("tokens")]
    public async Task Review_WhenPoolHasOneConnection_ShouldListWhatIsUnestimatedInTheProjectsUnit(string unit)
    {
        await using (var connection = await _database.OpenAsync())
        {
            await connection.ExecuteAsync("UPDATE project SET estimate_unit = @unit WHERE id = @id", new { unit, id = SeedIds.Projects.Ship });
        }
        var reads = new WorkTreeReads(_single, new CriteriaEvaluator(new SettableCurrentUser()), new SprintsGate(_single), TimeProvider.System);
        var checks = new BacklogChecks(reads, TimeProvider.System, new TokenEstimates(_single));

        var review = await checks.ReviewAsync(SeedIds.Projects.Ship);

        var unestimated = review.Checks.Single(c => c.Id == "unestimated").ItemIds;
        unestimated.Intersect([_pointed, _tokened, _summed]).ShouldBe(
            unit == "tokens" ? [_pointed] : [_tokened, _summed], ignoreOrder: true);
    }

    // At the top of the stack, so the checked rows hold these.
    private static async Task<Guid> InsertAsync(NpgsqlConnection connection, Func<WorkItemBuilder, WorkItemBuilder> arrange)
        => await arrange(new WorkItemBuilder(SeedIds.Projects.Ship).WithBacklogOrder("0" + Guid.NewGuid().ToString("N"))).InsertAsync(connection);
}
