using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Application.Features.WorkItems.Rules;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Contracts.WorkItems;
using ShipLean.WebApi.Tests.WorkItems.Store;
using static ShipLean.TestSupport.Contracts.WorkItems.WorkItemContractSupport;

namespace ShipLean.WebApi.Tests.WorkItems.Rules;

// A project with sprints off never gives an item a sprint it didn't have, except through an import.
[TestFixture]
public class SprintsOffSprintAssignmentTests : PostgresWorkItemStoreTestBase
{
    private static readonly DateOnly _today = new(2026, 10, 29);

    private WorkItemStore RealStore() => Arrangement.CreateStore(new WorkItemRules(new FakeTimeProvider(new DateTimeOffset(2026, 10, 29, 12, 0, 0, TimeSpan.Zero))), Actor);

    private async Task<Guid> ArrangeSprintAsync(ArrangedProject project, string name, int startOffset, int endOffset)
    {
        var id = Guid.NewGuid();
        await ExecuteAsync(
            "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@id, @projectId, @name, @start, @end)",
            new { id, projectId = project.ProjectId, name, start = _today.AddDays(startOffset), end = _today.AddDays(endOffset) });
        return id;
    }

    private static readonly DateTimeOffset _importedAt = new(2026, 9, 28, 17, 45, 0, TimeSpan.Zero);

    private static ImportedWorkItem ImportedInto(ArrangedProject project, Guid sprintId, DateTimeOffset changedAt) => new(
        new OriginalSystemDto("jira", "PLATFORM-1", "https://jira.example.com/browse/PLATFORM-1"), 7000, WorkItemTypeId.Bug, "Imported", "", [], "", null,
        project.StateId(WorkItemTypeId.Bug, StateCategory.Proposed), null, sprintId, 2, null, null, [], [], SeedIds.Users.Sam, _importedAt, SeedIds.Users.Sam, changedAt, _importedAt,
        [new ImportedRevision(SeedIds.Users.Sam, changedAt, [])]);

    private Task TurnSprintsOffAsync(ArrangedProject project)
        => ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @projectId", new { projectId = project.ProjectId });

    [TestCase(false)]
    [TestCase(true)]
    public async Task UpdateItem_WhenSprintsOffAndSprintSet_ShouldBeRefused(bool hasAnOldSprint)
    {
        var store = RealStore();
        var project = await Arrangement.ArrangeProjectAsync();
        var old = await ArrangeSprintAsync(project, "Old", -20, -10);
        var other = await ArrangeSprintAsync(project, "Other", 4, 10);
        var item = await CreateAsync(store, project, WorkItemTypeId.Story, "Item", changes: hasAnOldSprint ? new WorkItemChanges { Sprint = new(old) } : null);
        await TurnSprintsOffAsync(project);

        var refusal = await Should.ThrowAsync<ApiException>(() => PatchAsync(store, item.Id, 1, new WorkItemChanges { Sprint = new(other) }));

        refusal.Code.ShouldBe(ApiErrorCodes.SprintsDisabled);
        (await store.GetAsync(item.Id)).SprintId.ShouldBe(hasAnOldSprint ? old : null);
    }

    [Test]
    public async Task CreateItem_WhenSprintsOffAndSprintGiven_ShouldBeRefused()
    {
        var store = RealStore();
        var project = await Arrangement.ArrangeProjectAsync();
        var sprint = await ArrangeSprintAsync(project, "Current", -3, 3);
        await TurnSprintsOffAsync(project);

        var refusal = await Should.ThrowAsync<ApiException>(
            () => CreateAsync(store, project, WorkItemTypeId.Story, "Item", changes: new WorkItemChanges { Sprint = new(sprint) }));

        refusal.Code.ShouldBe(ApiErrorCodes.SprintsDisabled);
    }

    [Test]
    public async Task UpdateItem_WhenSprintsOffAndItemHasAnOldSprint_ShouldSaveTheTitle()
    {
        var store = RealStore();
        var project = await Arrangement.ArrangeProjectAsync();
        var old = await ArrangeSprintAsync(project, "Old", -20, -10);
        var item = await CreateAsync(store, project, WorkItemTypeId.Story, "Item", changes: new WorkItemChanges { Sprint = new(old) });
        await TurnSprintsOffAsync(project);

        await PatchAsync(store, item.Id, 1, new WorkItemChanges { Title = new("Renamed"), Sprint = new(old) });
        var kept = await store.GetAsync(item.Id);
        await PatchAsync(store, item.Id, 2, new WorkItemChanges { Sprint = new(null) });

        kept.Title.ShouldBe("Renamed");
        kept.SprintId.ShouldBe(old);
        (await store.GetAsync(item.Id)).SprintId.ShouldBeNull();
    }

    [Test]
    public async Task StartStory_WhenSprintsOffAndAPlannedSprintHasBegun_ShouldStaySprintless()
    {
        var store = RealStore();
        var project = await Arrangement.ArrangeProjectAsync();
        await ArrangeSprintAsync(project, "Planned before the switch", -1, 12);
        var item = await CreateAsync(store, project, WorkItemTypeId.Story, "Item");
        await TurnSprintsOffAsync(project);

        var result = await PatchAsync(store, item.Id, 1, new WorkItemChanges { State = new(project.StateId(WorkItemTypeId.Story, StateCategory.InProgress)) });

        (await store.GetAsync(item.Id)).SprintId.ShouldBeNull();
        result.Notices.ShouldNotContain("sprinted");
    }

    [Test]
    public async Task Import_WhenSprintsOff_ShouldBringSprintsIn()
    {
        var store = RealStore();
        var project = await Arrangement.ArrangeProjectAsync();
        var first = await ArrangeSprintAsync(project, "First", -20, -10);
        var second = await ArrangeSprintAsync(project, "Second", -9, -1);
        await TurnSprintsOffAsync(project);

        var imported = await store.ImportAsync(project.ProjectId, project.ImportJobId, ImportedInto(project, first, _importedAt), CancellationToken.None);
        var onFirstRun = (await store.GetAsync(imported.Id)).SprintId;
        await store.ImportAsync(project.ProjectId, project.ImportJobId, ImportedInto(project, second, _importedAt.AddDays(1)), CancellationToken.None);

        onFirstRun.ShouldBe(first);
        (await store.GetAsync(imported.Id)).SprintId.ShouldBe(second);
    }
}
