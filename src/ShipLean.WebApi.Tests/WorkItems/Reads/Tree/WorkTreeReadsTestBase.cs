using System.Text.Json;
using Dapper;
using ShipLean.Application.Criteria;
using ShipLean.Application.Features.Sprints;
using ShipLean.Application.Features.WorkItems.Reads.Tree;
using ShipLean.Contracts.Criteria;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Contracts.Users;
using ShipLean.TestSupport.Contracts.WorkItems;
using ShipLean.WebApi.Tests.WorkItems.Store;

namespace ShipLean.WebApi.Tests.WorkItems.Reads.Tree;

// One seeded clone per class; every test arranges a project of its own and builds items with WorkItemBuilder.
public abstract class WorkTreeReadsTestBase
{
    private PostgresWorkItemStoreArrangement _arrangement = null!;
    private Npgsql.NpgsqlDataSource _dataSource = null!;

    protected CriteriaEvaluator Evaluator { get; } = new(new SettableCurrentUser());

    protected WorkTreeReads Reads { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task CreateDatabase()
    {
        _arrangement = await PostgresWorkItemStoreArrangement.CreateAsync();
        _dataSource = Npgsql.NpgsqlDataSource.Create(Application.Database.DatabaseServices.PinUtc(_arrangement.Database.ConnectionString));
        Reads = new WorkTreeReads(_dataSource, Evaluator, new SprintsGate(_dataSource), TimeProvider.System);
    }

    [OneTimeTearDown]
    public async Task DropDatabase()
    {
        await _dataSource.DisposeAsync();
        await _arrangement.DisposeAsync();
    }

    // The tree reads over the same database with another evaluator.
    protected WorkTreeReads ReadsWith(ICriteriaEvaluator evaluator)
        => new(_dataSource, evaluator, new SprintsGate(_dataSource), TimeProvider.System);

    protected async Task SetSprintsEnabledAsync(ArrangedProject project, bool enabled)
    {
        await using var connection = await _arrangement.Database.OpenAsync();
        await connection.ExecuteAsync("UPDATE project SET sprints_enabled = @enabled WHERE id = @id", new { enabled, id = project.ProjectId });
    }

    protected Task<ArrangedProject> ArrangeProjectAsync() => _arrangement.ArrangeProjectAsync();

    // Inserts the item described by `configure` into the project and returns its id.
    protected async Task<Guid> AddAsync(ArrangedProject project, string type, Action<WorkItemBuilder>? configure = null)
    {
        var builder = new WorkItemBuilder(project.ProjectId).WithType(type);
        configure?.Invoke(builder);
        await using var connection = await _arrangement.Database.OpenAsync();
        return await builder.InsertAsync(connection);
    }

    // A state the arranged project doesn't have, such as a Resolved one.
    protected async Task<Guid> AddStateAsync(ArrangedProject project, string type, string name, string category)
    {
        var id = Guid.NewGuid();
        await using var connection = await _arrangement.Database.OpenAsync();
        await connection.ExecuteAsync(
            "INSERT INTO state (id, project_id, type, name, category, sort_order) VALUES (@id, @projectId, @type, @name, @category, 100)",
            new { id, projectId = project.ProjectId, type, name, category });
        return id;
    }

    protected async Task<Guid> AddSprintAsync(ArrangedProject project, string name)
    {
        var id = Guid.NewGuid();
        await using var connection = await _arrangement.Database.OpenAsync();
        await connection.ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@id, @projectId, @name, current_date - 3, current_date + 3)",
            new { id, projectId = project.ProjectId, name });
        return id;
    }

    // A sprint whose dates are days from today (UTC, as SprintLabels.Today), with its rollover decided or not, live or archived.
    protected async Task<Guid> AddSprintAsync(ArrangedProject project, string name, int startDays, int endDays, string? rolloverStatus = null, bool archived = false)
    {
        var id = Guid.NewGuid();
        var today = ShipLean.Core.SprintLabels.Today(TimeProvider.System);
        await using var connection = await _arrangement.Database.OpenAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO sprint (id, project_id, name, start_date, end_date, rollover_status, archived_at)
            VALUES (@id, @projectId, @name, @start, @end, @rolloverStatus, CASE WHEN @archived THEN now() END)
            """,
            new { id, projectId = project.ProjectId, name, start = today.AddDays(startDays), end = today.AddDays(endDays), rolloverStatus, archived });
        return id;
    }

    protected async Task SetRevisionAsync(Guid itemId, int revision)
    {
        await using var connection = await _arrangement.Database.OpenAsync();
        await connection.ExecuteAsync("UPDATE work_item SET revision = @revision WHERE id = @itemId", new { itemId, revision });
    }

    protected async Task SetParentAsync(Guid itemId, Guid parentId)
    {
        await using var connection = await _arrangement.Database.OpenAsync();
        await connection.ExecuteAsync("UPDATE work_item SET parent_id = @parentId, parent_type = (SELECT p.type FROM work_item p WHERE p.id = @parentId) WHERE id = @itemId", new { itemId, parentId });
    }

    protected async Task SetCriteriaAsync(Guid itemId)
    {
        await using var connection = await _arrangement.Database.OpenAsync();
        await connection.ExecuteAsync("UPDATE work_item SET acceptance_criteria = '[{\"text\":\"It works\",\"done\":false}]'::jsonb WHERE id = @itemId", new { itemId });
    }

    protected static CriteriaJson Where(string field, CriteriaOp op, string value)
        => new(CriteriaMatch.All, [new CriteriaClause(field, op, JsonSerializer.SerializeToElement(value))]);

    protected static Guid Closed(ArrangedProject project, string type) => project.StateId(Enum.Parse<WorkItemTypeId>(type, ignoreCase: true), StateCategory.Completed);

    protected static Guid Removed(ArrangedProject project, string type) => project.StateId(Enum.Parse<WorkItemTypeId>(type, ignoreCase: true), StateCategory.Removed);

    protected static Guid Active(ArrangedProject project, string type) => project.StateId(Enum.Parse<WorkItemTypeId>(type, ignoreCase: true), StateCategory.InProgress);
}
