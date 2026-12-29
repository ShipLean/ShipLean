using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.WebApi.Tests.WorkItems.Reads.Estimates;

// The rule of an item's estimate (SHIP-177 contract C2), run over the SQL function and over the in-memory version.
public abstract class TokenEstimatesContract
{
    protected abstract ITokenEstimates Estimates { get; }

    protected abstract Task<Guid> ArrangeProjectAsync(bool tokens = true);

    protected abstract Task<Guid> AddAsync(
        Guid projectId, WorkItemTypeId type, Guid? parentId = null, long? estimate = null, StateCategory state = StateCategory.Proposed);

    protected abstract Task MoveUnderAsync(Guid itemId, Guid parentId);

    [Test]
    public async Task For_WhenTaskEstimated_ShouldAddUpToStoryFeatureAndEpic()
    {
        var project = await ArrangeProjectAsync();
        var epic = await AddAsync(project, WorkItemTypeId.Epic);
        var feature = await AddAsync(project, WorkItemTypeId.Feature, epic);
        var story = await AddAsync(project, WorkItemTypeId.Story, feature);
        var task = await AddAsync(project, WorkItemTypeId.Task, story, 60_000);

        var estimates = (await Estimates.ForAsync(project, [epic, feature, story, task]))!;

        var sum = new TokenEstimateDto(null, 60_000, 60_000, 0, false);
        estimates[epic].ShouldBe(sum);
        estimates[feature].ShouldBe(sum);
        estimates[story].ShouldBe(sum);
        estimates[task].ShouldBe(new TokenEstimateDto(60_000, null, 60_000, 0, false));
    }

    [Test]
    public async Task For_WhenStoryHasOwnEstimate_ShouldNotAddItsTasks()
    {
        var project = await ArrangeProjectAsync();
        var feature = await AddAsync(project, WorkItemTypeId.Feature);
        var story = await AddAsync(project, WorkItemTypeId.Story, feature, 100_000);
        await AddAsync(project, WorkItemTypeId.Task, story, 30_000);
        await AddAsync(project, WorkItemTypeId.Task, story, 40_000);

        var estimates = (await Estimates.ForAsync(project, [feature, story]))!;

        estimates[feature].ShouldBe(new TokenEstimateDto(null, 100_000, 100_000, 0, false));
        estimates[story].ShouldBe(new TokenEstimateDto(100_000, 70_000, 100_000, 0, false));
    }

    [Test]
    public async Task For_WhenStoryHasOwnEstimate_ShouldNotCountItsUnestimatedTasksAbove()
    {
        var project = await ArrangeProjectAsync();
        var feature = await AddAsync(project, WorkItemTypeId.Feature);
        var story = await AddAsync(project, WorkItemTypeId.Story, feature, 100_000);
        await AddAsync(project, WorkItemTypeId.Task, story);

        var estimates = (await Estimates.ForAsync(project, [feature, story]))!;

        estimates[feature].ShouldBe(new TokenEstimateDto(null, 100_000, 100_000, 0, false));
        estimates[story].ShouldBe(new TokenEstimateDto(100_000, null, 100_000, 1, false));
    }

    [Test]
    public async Task For_WhenChildrenClosed_ShouldKeepTheSumAndLowerWhatIsLeft()
    {
        var project = await ArrangeProjectAsync();
        var story = await AddAsync(project, WorkItemTypeId.Story);
        var closed = await AddAsync(project, WorkItemTypeId.Task, story, 30_000, StateCategory.Completed);
        await AddAsync(project, WorkItemTypeId.Task, story, 40_000);

        var estimates = (await Estimates.ForAsync(project, [story, closed]))!;

        estimates[story].ShouldBe(new TokenEstimateDto(null, 70_000, 40_000, 0, false));
        estimates[closed].ShouldBe(new TokenEstimateDto(30_000, null, 0, 0, false));
    }

    [Test]
    public async Task For_WhenOwnEstimateAndSomeTasksClosed_ShouldLeaveItInFull()
    {
        var project = await ArrangeProjectAsync();
        var story = await AddAsync(project, WorkItemTypeId.Story, estimate: 100_000);
        await AddAsync(project, WorkItemTypeId.Task, story, 30_000, StateCategory.Completed);

        var estimates = (await Estimates.ForAsync(project, [story]))!;

        estimates[story].ShouldBe(new TokenEstimateDto(100_000, 30_000, 100_000, 0, false));
    }

    [Test]
    public async Task For_WhenParentRemoved_ShouldCountItsChildrenAbove()
    {
        var project = await ArrangeProjectAsync();
        var feature = await AddAsync(project, WorkItemTypeId.Feature);
        var story = await AddAsync(project, WorkItemTypeId.Story, feature, 500_000, StateCategory.Removed);
        await AddAsync(project, WorkItemTypeId.Task, story, 20_000);
        await AddAsync(project, WorkItemTypeId.Task, story);
        await AddAsync(project, WorkItemTypeId.Task, story, 90_000, StateCategory.Removed);

        var estimates = (await Estimates.ForAsync(project, [feature]))!;

        estimates[feature].ShouldBe(new TokenEstimateDto(null, 20_000, 20_000, 1, false));
    }

    [Test]
    public async Task For_WhenItemRemoved_ShouldHaveNothingLeft()
    {
        var project = await ArrangeProjectAsync();
        var story = await AddAsync(project, WorkItemTypeId.Story, estimate: 100_000, state: StateCategory.Removed);

        var estimates = (await Estimates.ForAsync(project, [story]))!;

        estimates[story].ShouldBe(new TokenEstimateDto(100_000, null, 0, 0, false));
    }

    [TestCase(StateCategory.InProgress)]
    [TestCase(StateCategory.Resolved)]
    public async Task For_WhenChildStarted_ShouldStillBeLeft(StateCategory state)
    {
        var project = await ArrangeProjectAsync();
        var story = await AddAsync(project, WorkItemTypeId.Story);
        var task = await AddAsync(project, WorkItemTypeId.Task, story, 10_000, state);

        var estimates = (await Estimates.ForAsync(project, [story, task]))!;

        estimates[story].ShouldBe(new TokenEstimateDto(null, 10_000, 10_000, 0, false));
        estimates[task].ShouldBe(new TokenEstimateDto(10_000, null, 10_000, 0, false));
    }

    [Test]
    public async Task For_WhenLiveItemUnderRemovedOne_ShouldNotCountTheOneAbove()
    {
        var project = await ArrangeProjectAsync();
        var feature = await AddAsync(project, WorkItemTypeId.Feature);
        var story = await AddAsync(project, WorkItemTypeId.Story, feature);
        var removed = await AddAsync(project, WorkItemTypeId.Task, story, state: StateCategory.Removed);
        await AddAsync(project, WorkItemTypeId.Task, removed);

        var estimates = (await Estimates.ForAsync(project, [feature, story]))!;

        // Only the live task: the story above it has something under it, past the removed item.
        estimates[feature].ShouldBe(new TokenEstimateDto(null, null, 0, 1, false));
        estimates[story].ShouldBe(new TokenEstimateDto(null, null, 0, 1, false));
    }

    [Test]
    public async Task For_WhenNothingEstimated_ShouldGiveNullNotZero()
    {
        var project = await ArrangeProjectAsync();
        var story = await AddAsync(project, WorkItemTypeId.Story);

        var estimates = (await Estimates.ForAsync(project, [story]))!;

        estimates[story].ShouldBe(new TokenEstimateDto(null, null, 0, 0, false));
    }

    [Test]
    public async Task For_WhenChildHasNone_ShouldCountItUnestimated()
    {
        var project = await ArrangeProjectAsync();
        var feature = await AddAsync(project, WorkItemTypeId.Feature);
        var story = await AddAsync(project, WorkItemTypeId.Story, feature);
        await AddAsync(project, WorkItemTypeId.Task, story);
        await AddAsync(project, WorkItemTypeId.Story, feature);
        var emptied = await AddAsync(project, WorkItemTypeId.Story, feature);
        await AddAsync(project, WorkItemTypeId.Task, emptied, state: StateCategory.Removed);

        var estimates = (await Estimates.ForAsync(project, [feature]))!;

        // The task, the story with no children and the story whose only task is removed; not the story over a live task.
        estimates[feature].ShouldBe(new TokenEstimateDto(null, null, 0, 3, false));
    }

    [TestCase(WorkItemTypeId.Bau)]
    [TestCase(WorkItemTypeId.Meeting)]
    public async Task For_WhenChildIsBau_ShouldNotCountIt(WorkItemTypeId type)
    {
        var project = await ArrangeProjectAsync();
        var story = await AddAsync(project, WorkItemTypeId.Story);
        await AddAsync(project, type, story);
        await AddAsync(project, WorkItemTypeId.Task, story, 10_000);

        var estimates = (await Estimates.ForAsync(project, [story]))!;

        estimates[story].ShouldBe(new TokenEstimateDto(null, 10_000, 10_000, 0, false));
    }

    [TestCase(125_000, false)]
    [TestCase(125_001, true)]
    public async Task For_WhenSumOverByMoreThanAQuarter_ShouldSaySo(long sum, bool over)
    {
        var project = await ArrangeProjectAsync();
        var story = await AddAsync(project, WorkItemTypeId.Story, estimate: 100_000);
        await AddAsync(project, WorkItemTypeId.Task, story, sum);

        var estimates = (await Estimates.ForAsync(project, [story]))!;

        estimates[story].SumOver.ShouldBe(over);
    }

    [Test]
    public async Task For_WhenProjectInPoints_ShouldGiveNull()
    {
        var project = await ArrangeProjectAsync(tokens: false);
        var story = await AddAsync(project, WorkItemTypeId.Story, estimate: 100_000);

        (await Estimates.ForAsync(project, [story])).ShouldBeNull();
        (await Estimates.ForAsync(project, [])).ShouldBeNull();
        (await Estimates.UnitAsync(project)).ShouldBe(EstimateUnit.Points);
    }

    [Test]
    public async Task For_WhenItemInAnotherProject_ShouldGiveNothingOfIt()
    {
        var project = await ArrangeProjectAsync();
        var other = await ArrangeProjectAsync();
        var story = await AddAsync(other, WorkItemTypeId.Story, estimate: 100_000);
        await AddAsync(other, WorkItemTypeId.Task, story, 10_000);

        var estimates = (await Estimates.ForAsync(project, [story]))!;

        estimates.ShouldHaveSingleItem().Value.ShouldBe(new TokenEstimateDto(null, null, 0, 0, false));
        (await Estimates.ForAsync(project, []))!.ShouldBeEmpty();
        (await Estimates.UnitAsync(project)).ShouldBe(EstimateUnit.Tokens);
    }

    [Test]
    public async Task For_WhenParentsFormACycle_ShouldEndAndCountNothingTwice()
    {
        var project = await ArrangeProjectAsync();
        var feature = await AddAsync(project, WorkItemTypeId.Feature);
        var under = await AddAsync(project, WorkItemTypeId.Feature, feature);
        await AddAsync(project, WorkItemTypeId.Story, feature, 10_000);
        await AddAsync(project, WorkItemTypeId.Story, under, 20_000);
        await MoveUnderAsync(feature, under);

        var estimates = (await Estimates.ForAsync(project, [feature, under]))!;

        var sum = new TokenEstimateDto(null, 30_000, 30_000, 0, false);
        estimates[feature].ShouldBe(sum);
        estimates[under].ShouldBe(sum);
    }
}
