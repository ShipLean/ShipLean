using System.Data.Common;
using ShipLean.Application.Fakes.WorkItems;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Application.Features.WorkItems.Rules;
using ShipLean.Contracts;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Contracts.Mcp;
using ShipLean.TestSupport.Contracts.WorkItems;

namespace ShipLean.WebApi.Tests.WorkItems.Store;

// The one place a state change meets the lock: what the store tells IStateLocks, and what it does with the answer.
[TestFixture]
public class WorkItemStoreStateMoveTests : PostgresWorkItemStoreTestBase
{
    [TestCase("person", StateMoveSource.Person)]
    [TestCase("agent", StateMoveSource.Agent)]
    [TestCase("bulk", StateMoveSource.Bulk)]
    [TestCase("webhook", StateMoveSource.Webhook)]
    [TestCase("automation", StateMoveSource.Automation)]
    [TestCase("remove", StateMoveSource.Person)]
    public async Task Patch_WhenTheStateChanges_ShouldCallMoveOnceWithItsSource(string writer, StateMoveSource source)
    {
        var project = await Arrangement.ArrangeProjectAsync();
        var item = await CreateAsync(PassThroughStore(), project, WorkItemTypeId.Story, "Locked");
        var runId = Guid.NewGuid();
        var agent = new SettableCurrentAgent();
        if (writer is "agent")
        {
            agent.ActAs("Claude Code", "claude.ai", true);
        }

        var locks = new RecordingStateLocks();
        var store = Arrangement.CreateStore(new PassThroughWorkItemRules(), new FixedCurrentUser(Actor), locks, agent);
        var from = project.StateId(WorkItemTypeId.Story, StateCategory.Proposed);
        var to = project.StateId(WorkItemTypeId.Story, writer is "remove" ? StateCategory.Removed : StateCategory.InProgress);
        var patch = new WorkItemPatch(item.Revision, new WorkItemChanges { State = new(to) });

        switch (writer)
        {
            case "remove":
                await store.RemoveAsync(item.Id, item.Revision);
                break;
            case "bulk":
                await store.PatchAsync(item.Id, patch, WriteOptions.User with { Bulk = true });
                break;
            case "webhook":
                await store.PatchAsync(item.Id, patch, WriteOptions.FromWebhook("GitHub acme/api#12") with { AutomationRunId = runId });
                break;
            case "automation":
                await store.PatchAsync(item.Id, patch, WriteOptions.FromAutomation(runId, Actor, "Claude"));
                break;
            default:
                await store.PatchAsync(item.Id, patch, WriteOptions.User);
                break;
        }

        var move = locks.Moves.ShouldHaveSingleItem();
        move.ShouldBe(new StateMove(
            item.Id, item.Key, project.ProjectId, WorkItemTypeId.Story, from, to,
            writer is "webhook" ? null : Actor, source, writer is "webhook" or "automation" ? runId : null, move.At));
        Arrangement.Events.Published.ShouldContain(locks.Event(item.Id));
    }

    [Test]
    public async Task Patch_WhenOnlyOtherFieldsChange_ShouldNotCallMove()
    {
        var project = await Arrangement.ArrangeProjectAsync();
        var locks = new RecordingStateLocks();
        var store = Arrangement.CreateStore(new PassThroughWorkItemRules(), new FixedCurrentUser(Actor), locks);
        var item = await CreateAsync(store, project, WorkItemTypeId.Story, "Locked");
        var same = project.StateId(WorkItemTypeId.Story, StateCategory.Proposed);

        await PatchAsync(store, item.Id, item.Revision, new WorkItemChanges { Title = new("Renamed"), State = new(same) });

        locks.Moves.ShouldBeEmpty();
    }

    [Test]
    public async Task Patch_WhenMoveThrows_ShouldWriteNothing()
    {
        var project = await Arrangement.ArrangeProjectAsync();
        var item = await CreateAsync(PassThroughStore(), project, WorkItemTypeId.Story, "Locked");
        var locks = new RecordingStateLocks { Refusal = new InvalidOperationException("Held.") };
        var store = Arrangement.CreateStore(new PassThroughWorkItemRules(), new FixedCurrentUser(Actor), locks);
        var published = Arrangement.Events.Published.Count;
        var changes = new WorkItemChanges { Title = new("Renamed"), State = new(project.StateId(WorkItemTypeId.Story, StateCategory.InProgress)) };

        await Should.ThrowAsync<InvalidOperationException>(() => PatchAsync(store, item.Id, item.Revision, changes));

        var row = await QueryAsync<ItemRow>("SELECT title, state_id AS stateId, revision FROM work_item WHERE id = @Id", new { item.Id });
        row.ShouldBe(new ItemRow("Locked", project.StateId(WorkItemTypeId.Story, StateCategory.Proposed), 1));
        (await QueryAsync<int>("SELECT count(*)::int FROM revision WHERE work_item_id = @Id", new { item.Id })).ShouldBe(1);
        Arrangement.Events.Published.Count.ShouldBe(published);
    }

    [Test]
    public async Task Patch_WhenFromAutomation_ShouldStampTheStarterAndTheAgentAndAssignNobody()
    {
        var project = await Arrangement.ArrangeProjectAsync();
        var item = await CreateAsync(PassThroughStore(), project, WorkItemTypeId.Story, "Locked");
        var store = Arrangement.CreateStore(new WorkItemRules(TimeProvider.System), new NoRequestUser(), new RecordingStateLocks(), new NoRequestAgent());
        var changes = new WorkItemChanges { State = new(project.StateId(WorkItemTypeId.Story, StateCategory.InProgress)) };

        await store.PatchAsync(item.Id, new WorkItemPatch(item.Revision, changes), WriteOptions.FromAutomation(Guid.NewGuid(), SeedIds.Users.Priya, "Claude"));

        var stamp = await QueryAsync<StampRow>(
            """
            SELECT r.changed_by AS changedBy, r.agent_name AS agentName, w.changed_by AS itemChangedBy, w.assigned_to AS assignee
            FROM work_item w JOIN revision r ON r.work_item_id = w.id AND r.rev = w.revision WHERE w.id = @Id
            """,
            new { item.Id });
        stamp.ShouldBe(new StampRow(SeedIds.Users.Priya, "Claude", SeedIds.Users.Priya, null));
    }

    private sealed record ItemRow(string Title, Guid StateId, int Revision);

    private sealed record StampRow(Guid ChangedBy, string AgentName, Guid ItemChangedBy, Guid? Assignee);

    // Keeps every move and answers with one event per move, or refuses.
    private sealed class RecordingStateLocks : IStateLocks
    {
        private readonly List<StateMove> _moves = [];

        public IReadOnlyList<StateMove> Moves => _moves;

        public Exception? Refusal { get; init; }

        public ProjectEvent Event(Guid itemId) => new CodeCommentsChanged(_moves[0].ProjectId, itemId);

        public Task<IReadOnlyList<ProjectEvent>> MoveAsync(StateMove move, DbTransaction transaction, CancellationToken cancellationToken = default)
        {
            if (Refusal is not null)
            {
                throw Refusal;
            }

            _moves.Add(move);
            return Task.FromResult<IReadOnlyList<ProjectEvent>>([Event(move.WorkItemId)]);
        }
    }

    // An automation write runs in the background, where there is no request to ask.
    private sealed class NoRequestUser : ICurrentUser
    {
        public Guid Id => throw new InvalidOperationException("No request.");
    }

    private sealed class NoRequestAgent : ICurrentAgent
    {
        public string? Name => throw new InvalidOperationException("No request.");

        public string? Host => throw new InvalidOperationException("No request.");

        public bool Verified => throw new InvalidOperationException("No request.");
    }
}
