using ShipLean.Application.Fakes.WorkItems;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport.Contracts.WorkItems;
using Shouldly;
using static ShipLean.TestSupport.Contracts.WorkItems.WorkItemContractSupport;

namespace ShipLean.UnitTest.Contracts.WorkItems;

// The fake matches Postgres: a Related link with a meeting at either end is one link whichever end adds it, so the second add changes nothing.
// Two ordinary items keep a link each way.
[TestFixture]
public class InMemoryMeetingLinkTests
{
    private static readonly WorkItemTypeId Feature = WorkItemTypeId.Feature;

    private static async Task<(InMemoryWorkItemStore Store, WriteResult First, WriteResult Second)> ArrangeAsync(WorkItemTypeId firstType, WorkItemTypeId secondType)
    {
        var store = InMemoryWorkItemArrangement.CreateStore(new PassThroughWorkItemRules(), Actor);
        var project = InMemoryWorkItemArrangement.Arrange(store);
        return (store, await CreateAsync(store, project, firstType, "First"), await CreateAsync(store, project, secondType, "Second"));
    }

    private static Task<WriteOutcome> RelateAsync(InMemoryWorkItemStore store, WriteResult from, WriteResult to, int revision)
        => store.PatchAsync(from.Id, new WorkItemPatch(revision, new WorkItemChanges { AddLinks = [new LinkValue(LinkType.Related, to.Id, to.Key, null, null)] }), WriteOptions.User);

    [Test]
    public async Task Patch_WhenMeetingLinkedToItemThenItemToMeeting_ShouldKeepOneLink()
    {
        var (store, meeting, feature) = await ArrangeAsync(WorkItemTypeId.Meeting, Feature);
        Written(await RelateAsync(store, meeting, feature, 1));

        Written(await RelateAsync(store, feature, meeting, 1));

        (await store.GetAsync(meeting.Id)).Links.Count.ShouldBe(1);
        (await store.GetAsync(feature.Id)).Links.ShouldBeEmpty();
    }

    [Test]
    public async Task Patch_WhenItemLinkedToMeetingThenMeetingToItem_ShouldKeepOneLink()
    {
        var (store, meeting, feature) = await ArrangeAsync(WorkItemTypeId.Meeting, Feature);
        Written(await RelateAsync(store, feature, meeting, 1));

        Written(await RelateAsync(store, meeting, feature, 1));

        (await store.GetAsync(feature.Id)).Links.Count.ShouldBe(1);
        (await store.GetAsync(meeting.Id)).Links.ShouldBeEmpty();
    }

    [Test]
    public async Task Patch_WhenTwoItemsLinkedBothWays_ShouldKeepBothLinks()
    {
        var (store, first, second) = await ArrangeAsync(Feature, Feature);
        Written(await RelateAsync(store, first, second, 1));

        Written(await RelateAsync(store, second, first, 1));

        (await store.GetAsync(first.Id)).Links.Count.ShouldBe(1);
        (await store.GetAsync(second.Id)).Links.Count.ShouldBe(1);
    }
}
