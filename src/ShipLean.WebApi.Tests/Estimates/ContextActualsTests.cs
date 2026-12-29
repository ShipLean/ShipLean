using Dapper;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Estimates;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;

namespace ShipLean.WebApi.Tests.Estimates;

// The store over task_context_report (SHIP-177 contract C9). Every test has its own database: medians read a whole project.
[TestFixture]
public class ContextActualsTests
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private FreshDatabase _database = null!;
    private NpgsqlDataSource _dataSource = null!;
    private ContextActuals _actuals = null!;
    private int _tasks;

    [SetUp]
    public async Task SetUp()
    {
        _database = await FreshDatabase.CreateAsync();
        _dataSource = NpgsqlDataSource.Create(DatabaseServices.PinUtc(_database.ConnectionString));
        _actuals = new ContextActuals(_dataSource, TimeProvider.System);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _dataSource.DisposeAsync();
        await _database.DisposeAsync();
    }

    private async Task<Guid> TaskAsync(string? role = "mid", Guid? state = null, Guid? projectId = null)
    {
        await using var connection = await _database.OpenAsync();
        var builder = new WorkItemBuilder(projectId ?? SeedIds.Projects.Ship).WithType("task")
            .WithCreatedAt(Created.AddMinutes(_tasks++))
            .WithTags(role is null ? [] : ["model:" + role]);
        if (projectId is null)
        {
            builder.WithState(state ?? SeedIds.States.Ship.TaskClosed);
        }
        else
        {
            builder.WithStateNamed("Closed");
        }
        return await builder.InsertAsync(connection);
    }

    private async Task RecordAsync(Guid taskId, int usedK, bool measured = true, int? startK = null, int? compactions = null)
    {
        await using var connection = await _database.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await _actuals.RecordAsync(taskId, new ContextReport(usedK, startK, measured, compactions), transaction);
        await transaction.CommitAsync();
    }

    private async Task<Guid> MeasuredTaskAsync(int usedK, string? role = "mid", Guid? state = null, Guid? projectId = null)
    {
        var task = await TaskAsync(role, state, projectId);
        await RecordAsync(task, usedK);
        return task;
    }

    [Test]
    public async Task Actual_WhenReportedTwice_ShouldBeTheLargestMeasured()
    {
        var twice = await TaskAsync();
        await RecordAsync(twice, 90, startK: 40, compactions: 0);
        await RecordAsync(twice, 150, startK: 41, compactions: 1);
        await RecordAsync(twice, 120);
        var guessed = await TaskAsync();
        await RecordAsync(guessed, 400, measured: false);
        await RecordAsync(guessed, 60);
        await RecordAsync(guessed, 500, measured: false);
        var onlyGuesses = await TaskAsync();
        await RecordAsync(onlyGuesses, 70, measured: false);
        await RecordAsync(onlyGuesses, 80, measured: false);
        var silent = await TaskAsync();

        var actual = await _actuals.ForAsync([twice, guessed, onlyGuesses, silent]);

        actual[twice].ShouldBe(new ContextReport(150, 41, true, 1));
        actual[guessed].ShouldBe(new ContextReport(60, null, true, null));
        actual[onlyGuesses].ShouldBe(new ContextReport(80, null, false, null));
        actual.ShouldNotContainKey(silent);
        (await _actuals.ForAsync([])).ShouldBeEmpty();
    }

    [Test]
    public async Task Record_WhenTransactionRollsBack_ShouldStoreNothing()
    {
        var task = await TaskAsync();
        await using (var connection = await _database.OpenAsync())
        {
            await using var transaction = await connection.BeginTransactionAsync();
            await _actuals.RecordAsync(task, new ContextReport(10, null, true, null), transaction);
            await transaction.RollbackAsync();
        }

        (await _actuals.ForAsync([task])).ShouldBeEmpty();
    }

    [Test]
    public async Task Medians_WhenTenMeasuredTasks_ShouldGiveTheRolesMedian()
    {
        // 10, 20 ... 100: the median of ten is half way between 50 and 60.
        for (var i = 1; i <= 10; i++)
        {
            var task = await MeasuredTaskAsync(i * 10);
            // Neither a smaller report nor a larger guess changes the task's number.
            await RecordAsync(task, 1);
            await RecordAsync(task, 900, measured: false);
        }
        // Nine of a role, and a tenth that only guessed, one still open, one without a number and one in another project.
        for (var i = 0; i < 9; i++)
        {
            await MeasuredTaskAsync(50, "senior");
        }
        await RecordAsync(await TaskAsync("senior"), 50, measured: false);
        await MeasuredTaskAsync(50, "senior", SeedIds.States.Ship.TaskActive);
        await TaskAsync("senior");
        await using (var connection = await _database.OpenAsync())
        {
            var other = await connection.QuerySingleAsync<Guid>("SELECT id FROM project WHERE id <> @id LIMIT 1", new { id = SeedIds.Projects.Ship });
            await MeasuredTaskAsync(50, "senior", projectId: other);
        }
        // No model: tag, no role.
        for (var i = 0; i < 10; i++)
        {
            await MeasuredTaskAsync(50, role: null);
        }

        var medians = await _actuals.MediansAsync(SeedIds.Projects.Ship);

        medians.Keys.ShouldBe(["mid"]);
        medians["mid"].ShouldBe(new RoleMedian(55, 10));
    }

    // A later move into Closed than the one the builder records when it makes the task, which is at the time of the insert.
    private async Task CloseLaterAsync(Guid taskId)
    {
        await using var connection = await _database.OpenAsync();
        await new RevisionBuilder(taskId)
            .WithChangedAt(TimeProvider.System.GetUtcNow().AddHours(1))
            .WithChanges($$"""[{"field":"{{FieldIds.State}}","from":"{{SeedIds.States.Ship.TaskActive}}","to":"{{SeedIds.States.Ship.TaskClosed}}"}]""")
            .InsertAsync(connection);
    }

    [Test]
    public async Task Medians_WhenOverThirtyTasks_ShouldUseTheLastThirtyFinished()
    {
        // Sixteen made first and closed last, then five that are the oldest finished and so drop out, then fourteen.
        var closedLast = new List<Guid>();
        for (var i = 0; i < 16; i++)
        {
            closedLast.Add(await MeasuredTaskAsync(80));
        }
        for (var i = 0; i < 19; i++)
        {
            await MeasuredTaskAsync(10);
        }
        foreach (var task in closedLast)
        {
            await CloseLaterAsync(task);
        }

        var medians = await _actuals.MediansAsync(SeedIds.Projects.Ship);

        medians["mid"].ShouldBe(new RoleMedian(80, 30));
    }

    [Test]
    public async Task Medians_WhenTaskRemoved_ShouldNotCountIt()
    {
        for (var i = 0; i < 10; i++)
        {
            await MeasuredTaskAsync(20);
        }
        await MeasuredTaskAsync(500, state: SeedIds.States.Ship.TaskRemoved);

        var medians = await _actuals.MediansAsync(SeedIds.Projects.Ship);

        medians["mid"].ShouldBe(new RoleMedian(20, 10));
    }
}
