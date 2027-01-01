using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.WorkItems;
using ShipLean.Application.Features.WorkItems.Rules;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Contracts.WorkItems;
using ShipLean.WebApi.Tests.WorkItems.Store;
using static ShipLean.TestSupport.Contracts.WorkItems.WorkItemContractSupport;

namespace ShipLean.WebApi.Tests.WorkItems.Rules;

// What only the Postgres store does about sprints off; WorkItemSprintContract has what both stores do.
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

    private Task TurnSprintsOffAsync(ArrangedProject project)
        => ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @projectId", new { projectId = project.ProjectId });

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
    public async Task PatchMany_WhenSeveralItemsGetASprint_ShouldReadTheSettingOnce()
    {
        var store = RealStore();
        var project = await Arrangement.ArrangeProjectAsync();
        var sprint = await ArrangeSprintAsync(project, "Current", -3, 3);
        var items = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            items.Add((await CreateAsync(store, project, WorkItemTypeId.Story, $"Story {i}")).Id);
        }

        using var test = new Activity("sprint-setting-test").Start();
        var reads = 0;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Npgsql",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == test.TraceId && activity.Tags.Any(t => t.Key is "db.statement" or "db.query.text" && t.Value!.Contains("sprints_enabled", StringComparison.Ordinal)))
                {
                    Interlocked.Increment(ref reads);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        var outcome = await store.PatchManyAsync(
            [.. items.Select(id => (id, new WorkItemPatch(1, new WorkItemChanges { Sprint = new(sprint) })))], WriteOptions.User with { Bulk = true });

        outcome.Written.ShouldNotBeNull().Count.ShouldBe(3);
        reads.ShouldBe(1);
    }
}
