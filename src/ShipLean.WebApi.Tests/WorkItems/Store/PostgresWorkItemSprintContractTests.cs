using Dapper;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport.Contracts.WorkItems;

namespace ShipLean.WebApi.Tests.WorkItems.Store;

// WorkItemSprintContract on Postgres: one seeded clone for the class, a new project for every test.
[TestFixture]
public class PostgresWorkItemSprintContractTests : WorkItemSprintContract
{
    private static int _sprints;
    private PostgresWorkItemStoreArrangement _arrangement = null!;

    [OneTimeSetUp]
    public async Task CreateDatabase() => _arrangement = await PostgresWorkItemStoreArrangement.CreateAsync();

    [OneTimeTearDown]
    public async Task DropDatabase() => await _arrangement.DisposeAsync();

    protected override IWorkItemStore CreateStore(IWorkItemRules rules, Guid actorId) => _arrangement.CreateStore(rules, actorId);

    protected override Task<ArrangedProject> ArrangeProjectAsync() => _arrangement.ArrangeProjectAsync();

    protected override async Task<Guid> ArrangeSprintAsync(ArrangedProject project)
    {
        var id = Guid.NewGuid();
        var start = new DateOnly(2030, 1, 1).AddDays(14 * Interlocked.Increment(ref _sprints));
        await using var connection = await _arrangement.Database.OpenAsync();
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@id, @projectId, @name, @start, @end)",
            new { id, projectId = project.ProjectId, name = $"Sprint {id:N}", start, end = start.AddDays(13) });
        return id;
    }

    protected override async Task TurnSprintsOffAsync(ArrangedProject project)
    {
        await using var connection = await _arrangement.Database.OpenAsync();
        await connection.ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @projectId", new { projectId = project.ProjectId });
    }
}
