using System.Data.Common;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Application.Fakes.WorkItems;
using ShipLean.Contracts;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Contracts.WorkItems;

namespace ShipLean.WebApi.Tests.WorkItems.Store;

// A second import of an item whose state an automation holds. The store runs as the import job does, with no request user.
[TestFixture]
public class LockedImportTests : PostgresWorkItemStoreTestBase
{
    private static readonly DateTimeOffset At = new(2026, 9, 28, 17, 45, 0, TimeSpan.Zero);

    [Test]
    public async Task Import_WhenTheItemIsLocked_ShouldUpdateItAndKeepItsState()
    {
        var (store, project, first) = await ImportOnceAsync(Real());
        await HoldAsync(first.Id);
        var before = await StateRowAsync(first.Id);

        await ImportAsync(store, project, Completed(project) with { Title = "Renamed in the source" });

        var item = await store.GetAsync(first.Id);
        item.Title.ShouldBe("Renamed in the source");
        (await StateRowAsync(first.Id)).ShouldBe(before);
        var fields = await QueryAsync<string>(
            "SELECT string_agg(c->>'field', ',') FROM revision r, jsonb_array_elements(r.changes) c WHERE r.work_item_id = @Id AND r.rev = 2", new { first.Id });
        fields.ShouldBe("title");
        (await QueryAsync<string>("SELECT status FROM automation_run WHERE work_item_id = @Id", new { first.Id })).ShouldBe("claimed");
    }

    [Test]
    public async Task Import_WhenRunAgainAfterTheLock_ShouldBringTheStateIn()
    {
        var (store, project, first) = await ImportOnceAsync(Real());
        await HoldAsync(first.Id);
        await ImportAsync(store, project, Completed(project));
        // Leftover: the run no longer holds the item but is still open.
        await ExecuteAsync("UPDATE automation_run SET claimed_at = claimed_at - interval '6 minutes' WHERE work_item_id = @Id", new { first.Id });

        await ImportAsync(store, project, Completed(project));

        var row = await StateRowAsync(first.Id);
        row.ShouldBe((Completed(project).StateId, project.ColumnId(2), row.Order, Completed(project).StateChangedAt.UtcDateTime));
        (await QueryAsync<string>("SELECT end_reason FROM automation_run WHERE work_item_id = @Id", new { first.Id })).ShouldBe("overtaken");
    }

    [Test]
    public async Task Import_WhenTheStateChanges_ShouldTellTheLocksOnce()
    {
        var locks = new RecordingStateLocks();
        var (store, project, first) = await ImportOnceAsync(locks);

        await ImportAsync(store, project, Completed(project));
        await ImportAsync(store, project, Completed(project));

        var move = locks.Moves.ShouldHaveSingleItem();
        (move.WorkItemId, move.Key, move.FromStateId, move.ToStateId, move.Source, move.RunId).ShouldBe(
            (first.Id, first.Key, project.StateId(WorkItemTypeId.Bug, StateCategory.Proposed), Completed(project).StateId, StateMoveSource.Import, null));
        Arrangement.Events.Published.OfType<StateLockChanged>().Where(e => e.ProjectId == project.ProjectId).ShouldHaveSingleItem().WorkItemId.ShouldBe(first.Id);
    }

    private (IStateLocks Locks, IStateLockReads Reads) Real()
    {
        var reads = Arrangement.LockReads();
        return (new StateLocks(reads), reads);
    }

    private Task<(WorkItemStore Store, ArrangedProject Project, ImportResult First)> ImportOnceAsync(RecordingStateLocks locks)
        => ImportOnceAsync((locks, Arrangement.LockReads()));

    private async Task<(WorkItemStore Store, ArrangedProject Project, ImportResult First)> ImportOnceAsync((IStateLocks Locks, IStateLockReads Reads) locking)
    {
        var store = Arrangement.CreateStore(new PassThroughWorkItemRules(), new NoRequestUser(), locking.Locks, reads: locking.Reads);
        var project = await Arrangement.ArrangeProjectAsync();
        var first = await ImportAsync(store, project, Imported(project));
        return (store, project, first);
    }

    private static Task<ImportResult> ImportAsync(WorkItemStore store, ArrangedProject project, ImportedWorkItem item)
        => store.ImportAsync(project.ProjectId, project.ImportJobId, item, CancellationToken.None);

    private async Task HoldAsync(Guid itemId)
    {
        await using var connection = await Arrangement.Database.OpenAsync();
        await new AutomationRunRows(itemId).InsertAsync(connection);
    }

    private Task<(Guid State, string? Column, string? Order, DateTime ChangedAt)> StateRowAsync(Guid id)
        => QueryAsync<(Guid, string?, string?, DateTime)>("SELECT state_id, board_column_id, column_order, state_changed_at FROM work_item WHERE id = @id", new { id });

    private static ImportedWorkItem Completed(ArrangedProject project) => Imported(project) with
    {
        StateId = project.StateId(WorkItemTypeId.Bug, StateCategory.Completed),
        StateChangedAt = At.AddHours(1),
        ChangedAt = At.AddHours(1),
    };

    private static ImportedWorkItem Imported(ArrangedProject project) => new(
        new OriginalSystemDto("jira", "PLATFORM-1", "https://jira.example.com/browse/PLATFORM-1"),
        100,
        WorkItemTypeId.Bug,
        "Imported",
        "",
        [],
        "",
        null,
        project.StateId(WorkItemTypeId.Bug, StateCategory.Proposed),
        null,
        null,
        2,
        null,
        null,
        [],
        [],
        Actor,
        At,
        Actor,
        At,
        At,
        []);

    // An import job has no signed-in user.
    private sealed class NoRequestUser : ICurrentUser
    {
        public Guid Id => throw new InvalidOperationException("No signed-in user: this call has no request user.");
    }

    private sealed class RecordingStateLocks : IStateLocks
    {
        private readonly List<StateMove> _moves = [];

        public IReadOnlyList<StateMove> Moves => _moves;

        public Task<IReadOnlyList<ProjectEvent>> MoveAsync(StateMove move, DbTransaction transaction, CancellationToken cancellationToken = default)
        {
            _moves.Add(move);
            return Task.FromResult<IReadOnlyList<ProjectEvent>>([new StateLockChanged(move.ProjectId, move.WorkItemId, false)]);
        }
    }
}
