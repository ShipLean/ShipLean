using ShipLean.Application.Fakes.WorkItems;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Views;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport.Contracts.WorkItems;

namespace ShipLean.UnitTest.Contracts.WorkItems;

// The in-memory store's rollups count the started items, as the real reads do (the sprint splits are always 0 there).
[TestFixture]
public class InMemoryWorkItemRollupTests
{
    [Test]
    public async Task Rollups_WhenAChildIsStarted_ShouldCountItInProgress()
    {
        var store = InMemoryWorkItemArrangement.CreateStore(new PassThroughWorkItemRules(), WorkItemContractSupport.Actor);
        var project = InMemoryWorkItemArrangement.Arrange(store);
        var feature = await WorkItemContractSupport.CreateAsync(store, project, WorkItemTypeId.Feature, "Feature");
        var started = await WorkItemContractSupport.CreateAsync(store, project, WorkItemTypeId.Story, "Started", feature.Id);
        await WorkItemContractSupport.CreateAsync(store, project, WorkItemTypeId.Story, "Not started", feature.Id);
        var active = project.StateId(WorkItemTypeId.Story, StateCategory.InProgress);
        WorkItemContractSupport.Written(await store.PatchAsync(started.Id, new WorkItemPatch(1, new WorkItemChanges { State = new(active) }), WriteOptions.User));

        // A stale revision answers with the Feature as it reads now.
        var outcome = await store.PatchAsync(feature.Id, new WorkItemPatch(0, new WorkItemChanges { Title = new("Renamed") }), WriteOptions.User);

        outcome.Conflict.ShouldNotBeNull().Current.Rollups.ShouldBe([new RollupCountDto(WorkItemTypeId.Story, 2, 0, 0, 0, 1)]);
    }
}
