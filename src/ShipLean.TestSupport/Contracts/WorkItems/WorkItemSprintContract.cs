using ShipLean.Application.Fakes.WorkItems;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using Shouldly;
using static ShipLean.TestSupport.Contracts.WorkItems.WorkItemContractSupport;

namespace ShipLean.TestSupport.Contracts.WorkItems;

// What every IWorkItemStore does with a sprint once a project has sprints off: it never gives an item a sprint it didn't
// have, except through an import.
[TestFixture]
public abstract class WorkItemSprintContract
{
    private static readonly DateTimeOffset ImportedAt = new(2026, 9, 28, 17, 45, 0, TimeSpan.Zero);

    // As WorkItemStoreContract: CreateStore first, then ArrangeProjectAsync. A new project has sprints on.
    protected abstract IWorkItemStore CreateStore(IWorkItemRules rules, Guid actorId);

    protected abstract Task<ArrangedProject> ArrangeProjectAsync();

    // A sprint of the project; each call makes another one, and no two overlap.
    protected abstract Task<Guid> ArrangeSprintAsync(ArrangedProject project);

    protected abstract Task TurnSprintsOffAsync(ArrangedProject project);

    [TestCase(false)]
    [TestCase(true)]
    public async Task UpdateItem_WhenSprintsOffAndSprintSet_ShouldBeRefused(bool hasAnOldSprint)
    {
        var (store, project) = await ArrangeAsync();
        var old = await ArrangeSprintAsync(project);
        var other = await ArrangeSprintAsync(project);
        var item = await CreateAsync(store, project, WorkItemTypeId.Story, "Item");
        var revision = 1;
        if (hasAnOldSprint)
        {
            Written(await store.PatchAsync(item.Id, new(revision++, new() { Sprint = new(old) }), WriteOptions.User));
        }
        await TurnSprintsOffAsync(project);

        var refusal = await Should.ThrowAsync<ApiException>(() => store.PatchAsync(item.Id, new(revision, new() { Sprint = new(other) }), WriteOptions.User));

        refusal.Code.ShouldBe(ApiErrorCodes.SprintsDisabled);
        (await store.GetAsync(item.Id)).SprintId.ShouldBe(hasAnOldSprint ? old : null);
    }

    [Test]
    public async Task CreateItem_WhenSprintsOffAndSprintGiven_ShouldBeRefused()
    {
        var (store, project) = await ArrangeAsync();
        var sprint = await ArrangeSprintAsync(project);
        await TurnSprintsOffAsync(project);

        var refusal = await Should.ThrowAsync<ApiException>(
            () => store.CreateAsync(new(project.ProjectId, WorkItemTypeId.Story, "Item", null, sprint, null), WriteOptions.User));

        refusal.Code.ShouldBe(ApiErrorCodes.SprintsDisabled);
    }

    [Test]
    public async Task UpdateItem_WhenSprintsOffAndItemHasAnOldSprint_ShouldSaveTheTitle()
    {
        var (store, project) = await ArrangeAsync();
        var old = await ArrangeSprintAsync(project);
        var item = await CreateAsync(store, project, WorkItemTypeId.Story, "Item");
        Written(await store.PatchAsync(item.Id, new(1, new() { Sprint = new(old) }), WriteOptions.User));
        await TurnSprintsOffAsync(project);

        Written(await store.PatchAsync(item.Id, new(2, new() { Title = new("Renamed"), Sprint = new(old) }), WriteOptions.User));
        var kept = await store.GetAsync(item.Id);
        Written(await store.PatchAsync(item.Id, new(3, new() { Sprint = new(null) }), WriteOptions.User));

        kept.Title.ShouldBe("Renamed");
        kept.SprintId.ShouldBe(old);
        (await store.GetAsync(item.Id)).SprintId.ShouldBeNull();
    }

    [Test]
    public async Task Import_WhenSprintsOff_ShouldBringSprintsIn()
    {
        var (store, project) = await ArrangeAsync();
        var first = await ArrangeSprintAsync(project);
        var second = await ArrangeSprintAsync(project);
        await TurnSprintsOffAsync(project);

        var imported = await store.ImportAsync(project.ProjectId, project.ImportJobId, Item(project, first, ImportedAt), CancellationToken.None);
        var onFirstRun = (await store.GetAsync(imported.Id)).SprintId;
        await store.ImportAsync(project.ProjectId, project.ImportJobId, Item(project, second, ImportedAt.AddDays(1)), CancellationToken.None);

        onFirstRun.ShouldBe(first);
        (await store.GetAsync(imported.Id)).SprintId.ShouldBe(second);
    }

    private async Task<(IWorkItemStore Store, ArrangedProject Project)> ArrangeAsync()
    {
        var store = CreateStore(new PassThroughWorkItemRules(), Actor);
        return (store, await ArrangeProjectAsync());
    }

    private static ImportedWorkItem Item(ArrangedProject project, Guid sprintId, DateTimeOffset changedAt) => new(
        new OriginalSystemDto("jira", $"{project.Key}-SPR", "https://jira.example.com/browse/SPR"), 7000, WorkItemTypeId.Bug, "Imported", "", [], "", null,
        project.StateId(WorkItemTypeId.Bug, StateCategory.Proposed), null, sprintId, 2, null, null, [], [], SeedIds.Users.Sam, ImportedAt, SeedIds.Users.Sam, changedAt, ImportedAt,
        [new ImportedRevision(SeedIds.Users.Sam, changedAt, [])]);
}
