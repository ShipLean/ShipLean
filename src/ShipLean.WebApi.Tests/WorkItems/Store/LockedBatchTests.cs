using Dapper;
using ShipLean.Application.Features.AgentDispatch.Automations;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Application.Fakes.WorkItems;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Contracts.WorkItems;

namespace ShipLean.WebApi.Tests.WorkItems.Store;

// The batch write with the real lock reads: a row whose state an automation holds is left out only when it changes that state.
[TestFixture]
public class LockedBatchTests : PostgresWorkItemStoreTestBase
{
    private WorkItemStore _store = null!;
    private ArrangedProject _project = null!;

    [SetUp]
    public async Task ArrangeProject()
    {
        var reads = Arrangement.LockReads();
        _store = Arrangement.CreateStore(new PassThroughWorkItemRules(), new FixedCurrentUser(Actor), new StateLocks(reads), reads: reads);
        _project = await Arrangement.ArrangeProjectAsync();
    }

    private Guid Active => _project.StateId(WorkItemTypeId.Story, StateCategory.InProgress);

    private Guid Proposed => _project.StateId(WorkItemTypeId.Story, StateCategory.Proposed);

    // A story with a run that holds its state.
    private async Task<WriteResult> HeldAsync(string title)
    {
        var item = await CreateAsync(_store, _project, WorkItemTypeId.Story, title);
        await using var connection = await Arrangement.Database.OpenAsync();
        await new AutomationRunRows(item.Id).InsertAsync(connection);
        return item;
    }

    private static BatchWrite Write(WriteResult item, WorkItemChanges changes, int? expectedRevision = null)
        => new(item.Id, expectedRevision ?? item.Revision, changes, null);

    private Task<(Guid State, decimal? Points, int Revision)> RowAsync(WriteResult item)
        => QueryAsync<(Guid, decimal?, int)>("SELECT state_id, story_points, revision FROM work_item WHERE id = @Id", new { item.Id });

    [Test]
    public async Task Batch_WhenOneRowIsLocked_ShouldWriteTheOthersAndListIt()
    {
        var first = await HeldAsync("Held one");
        var free = await CreateAsync(_store, _project, WorkItemTypeId.Story, "Free");
        var second = await HeldAsync("Held two");
        var changes = new WorkItemChanges { State = new(Active), Points = new(5m) };

        var outcome = await _store.WriteBatchAsync([Write(second, changes), Write(free, changes), Write(first, changes)], WriteOptions.User with { Bulk = true });

        outcome.Written.Select(w => w.Id).ShouldBe([free.Id]);
        outcome.Stale.ShouldBeEmpty();
        outcome.Locked.Select(l => (l.Id, l.Key, l.AgentName)).ShouldBe(
            [(second.Id, second.Key, AutomationTexts.UnnamedAgent), (first.Id, first.Key, AutomationTexts.UnnamedAgent)]);
        outcome.Locked[0].Message.ShouldStartWith($"{second.Key} stays in New: ");
        (await RowAsync(free)).ShouldBe((Active, 5m, 2));
        (await RowAsync(first)).ShouldBe((Proposed, null, 1));
    }

    [Test]
    public async Task Batch_WhenALockedRowChangesOnlyPoints_ShouldWriteIt()
    {
        var held = await HeldAsync("Points");

        var outcome = await _store.WriteBatchAsync([Write(held, new() { Points = new(3m) })], WriteOptions.User);

        outcome.Locked.ShouldBeEmpty();
        (await RowAsync(held)).ShouldBe((Proposed, 3m, 2));
    }

    [Test]
    public async Task Batch_WhenALockedRowSetsTheStateItHas_ShouldWriteIt()
    {
        var held = await HeldAsync("Same state");

        var outcome = await _store.WriteBatchAsync([Write(held, new() { State = new(Proposed), Points = new(8m) })], WriteOptions.User);

        outcome.Locked.ShouldBeEmpty();
        (await RowAsync(held)).ShouldBe((Proposed, 8m, 2));
    }

    [Test]
    public async Task Batch_WhenEveryRowIsLocked_ShouldCommitNothing()
    {
        var first = await HeldAsync("All one");
        var second = await HeldAsync("All two");
        var hooked = false;
        var options = WriteOptions.User with
        {
            Bulk = true,
            InTransaction = (_, _) =>
            {
                hooked = true;
                return Task.CompletedTask;
            },
        };
        var published = Arrangement.Events.Published.Count;

        var outcome = await _store.WriteBatchAsync(
            [Write(first, new() { State = new(Active) }), Write(second, new() { State = new(Active) })], options);

        outcome.Written.ShouldBeEmpty();
        outcome.Locked.Select(l => l.Id).ShouldBe([first.Id, second.Id]);
        hooked.ShouldBeFalse();
        Arrangement.Events.Published.Count.ShouldBe(published);
        (await RowAsync(first)).ShouldBe((Proposed, null, 1));
    }

    [Test]
    public async Task Batch_WhenARowIsStaleAndLocked_ShouldReportItAsStaleOnly()
    {
        var held = await HeldAsync("Stale and held");

        var outcome = await _store.WriteBatchAsync([Write(held, new() { State = new(Active) }, expectedRevision: 7)], WriteOptions.User);

        outcome.Stale.Select(s => s.Current.Id).ShouldBe([held.Id]);
        outcome.Locked.ShouldBeEmpty();
    }
}
