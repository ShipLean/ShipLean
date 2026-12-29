using ShipLean.Application.Fakes.WorkItems;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using Shouldly;
using static ShipLean.TestSupport.Contracts.WorkItems.WorkItemContractSupport;

namespace ShipLean.TestSupport.Contracts.WorkItems;

// What every IWorkItemStore does with an estimate in tokens, and with the unit a project estimates in.
[TestFixture]
public abstract class WorkItemEstimateContract
{
    private const string TokensRefusal = "This project estimates in tokens. Send an estimate, such as 60k.";
    private const string PointsRefusal = "This project estimates in story points. Send points.";

    private static readonly DateTimeOffset Imported = new(2026, 9, 28, 17, 45, 0, TimeSpan.Zero);

    // As WorkItemStoreContract: CreateStore first, then ArrangeProjectAsync. A new project estimates in points.
    protected abstract IWorkItemStore CreateStore(IWorkItemRules rules, Guid actorId);

    protected abstract Task<ArrangedProject> ArrangeProjectAsync();

    protected abstract Task UseTokensAsync(Guid projectId);

    [Test]
    public async Task Patch_WhenEstimateSetInTokenProject_ShouldStoreItAndWriteOneRevision()
    {
        var (store, project) = await ArrangeAsync(tokens: true);
        var story = await CreateAsync(store, project, WorkItemTypeId.Story, "Story");

        var set = await PatchAsync(store, story.Id, 1, new() { EstimateTokens = new(60_000) });

        set.Revision.ShouldBe(2);
        var change = set.Changes.ShouldHaveSingleItem();
        change.Field.ShouldBe(FieldIds.EstimateTokens);
        change.To.GetInt64().ShouldBe(60_000);
        (await store.GetAsync(story.Id)).EstimateTokens.ShouldBe(60_000);

        var cleared = await PatchAsync(store, story.Id, 2, new() { EstimateTokens = new(null) });

        cleared.Revision.ShouldBe(3);
        (await store.GetAsync(story.Id)).EstimateTokens.ShouldBeNull();
    }

    [Test]
    public async Task Create_WhenEstimateSet_ShouldStoreItThroughCreateAndCreateMany()
    {
        var (store, project) = await ArrangeAsync(tokens: true);
        var create = new WorkItemCreate(project.ProjectId, WorkItemTypeId.Story, "Sized", null, null, new() { EstimateTokens = new(999_000_000_000_000) });

        var one = Written(await store.CreateAsync(create, WriteOptions.User));
        var many = Written((await store.CreateManyAsync([create], WriteOptions.User)).ShouldHaveSingleItem());

        (await store.GetAsync(one.Id)).EstimateTokens.ShouldBe(999_000_000_000_000);
        (await store.GetAsync(many.Id)).EstimateTokens.ShouldBe(999_000_000_000_000);
    }

    [Test]
    public async Task Patch_WhenPointsSetInTokenProject_ShouldRefuse()
    {
        var (store, project) = await ArrangeAsync(tokens: false);
        var story = await CreateAsync(store, project, WorkItemTypeId.Story, "Story");
        await PatchAsync(store, story.Id, 1, new() { Points = new(3m) });
        await UseTokensAsync(project.ProjectId);

        await ShouldRefuseAsync(() => PatchAsync(store, story.Id, 2, new() { Points = new(5m) }), "points", TokensRefusal);
        await ShouldRefuseAsync(() => PatchAsync(store, story.Id, 2, new() { Points = new(3m) }), "points", TokensRefusal);

        // Points left from before don't stop another write, and clearing them is allowed.
        await PatchAsync(store, story.Id, 2, new() { Title = new("Renamed") });
        await PatchAsync(store, story.Id, 3, new() { Points = new(null) });
        (await store.GetAsync(story.Id)).Points.ShouldBeNull();
    }

    [Test]
    public async Task Patch_WhenEstimateSetInPointsProject_ShouldRefuse()
    {
        var (store, project) = await ArrangeAsync(tokens: false);
        var story = await CreateAsync(store, project, WorkItemTypeId.Story, "Story");

        await ShouldRefuseAsync(() => PatchAsync(store, story.Id, 1, new() { EstimateTokens = new(5) }), "estimateTokens", PointsRefusal);

        Written(await store.PatchAsync(story.Id, new(1, new() { EstimateTokens = new(5) }), WriteOptions.User with { Bulk = true }));
        await PatchAsync(store, story.Id, 2, new() { EstimateTokens = new(null) });
        (await store.GetAsync(story.Id)).EstimateTokens.ShouldBeNull();
    }

    [TestCase(-1L)]
    [TestCase(999_000_000_000_001L)]
    public async Task Patch_WhenEstimateOutOfRange_ShouldRefuse(long estimate)
    {
        var (store, project) = await ArrangeAsync(tokens: true);
        var story = await CreateAsync(store, project, WorkItemTypeId.Story, "Story");

        await ShouldRefuseAsync(
            () => PatchAsync(store, story.Id, 1, new() { EstimateTokens = new(estimate) }), "estimateTokens", "An estimate runs from 0 to 999t.");
        (await store.GetAsync(story.Id)).EstimateTokens.ShouldBeNull();
    }

    [Test]
    public async Task PatchMany_WhenBulk_ShouldNotCheckTheUnit()
    {
        var (store, project) = await ArrangeAsync(tokens: true);
        var story = await CreateAsync(store, project, WorkItemTypeId.Story, "Story");

        var outcome = await store.PatchManyAsync([(story.Id, new(1, new() { Points = new(5m) }))], WriteOptions.User with { Bulk = true });

        outcome.Written.ShouldNotBeNull();
        (await store.GetAsync(story.Id)).Points.ShouldBe(5m);
    }

    [Test]
    public async Task Import_WhenPointsComeIntoATokenProject_ShouldStoreThem()
    {
        var (store, project) = await ArrangeAsync(tokens: true);

        var first = await store.ImportAsync(project.ProjectId, project.ImportJobId, Item(project, 2m), CancellationToken.None);
        (await store.GetAsync(first.Id)).Points.ShouldBe(2m);
        var again = await store.ImportAsync(project.ProjectId, project.ImportJobId, Item(project, 3m), CancellationToken.None);

        again.Created.ShouldBeFalse();
        (await store.GetAsync(first.Id)).Points.ShouldBe(3m);
    }

    private async Task<(IWorkItemStore Store, ArrangedProject Project)> ArrangeAsync(bool tokens)
    {
        var store = CreateStore(new PassThroughWorkItemRules(), Actor);
        var project = await ArrangeProjectAsync();
        if (tokens)
        {
            await UseTokensAsync(project.ProjectId);
        }

        return (store, project);
    }

    private static async Task<WriteResult> PatchAsync(IWorkItemStore store, Guid id, int revision, WorkItemChanges changes)
        => Written(await store.PatchAsync(id, new(revision, changes), WriteOptions.User));

    private static async Task ShouldRefuseAsync(Func<Task> write, string field, string message)
    {
        var refused = await Should.ThrowAsync<ApiException>(write);
        refused.Code.ShouldBe(ApiErrorCodes.Validation);
        refused.Field.ShouldBe(field);
        refused.Message.ShouldBe(message);
    }

    private static ImportedWorkItem Item(ArrangedProject project, decimal points) => new(
        new OriginalSystemDto("jira", $"{project.Key}-EST", "https://jira.example.com/browse/EST"),
        6000, WorkItemTypeId.Bug, "Imported", "", [], "", 2, project.StateId(WorkItemTypeId.Bug, StateCategory.Proposed),
        SeedIds.Users.Sam, null, 2, points, null, [], [], SeedIds.Users.Sam, Imported, SeedIds.Users.Sam, Imported, Imported, []);
}
