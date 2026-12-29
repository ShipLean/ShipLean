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

    [Test]
    public async Task Move_WhenItemHasAnEstimate_ShouldKeepIt()
    {
        var (store, project) = await ArrangeAsync(tokens: true);
        var story = await CreateAsync(store, project, WorkItemTypeId.Story, "Story");
        await PatchAsync(store, story.Id, 1, new() { EstimateTokens = new(60_000) });

        Written(await store.MoveAsync(story.Id, new MoveTarget(2, project.ColumnId(1), false, null, null, null), WriteOptions.User));

        var moved = await store.GetAsync(story.Id);
        moved.ColumnId.ShouldBe(project.ColumnId(1));
        moved.EstimateTokens.ShouldBe(60_000);
    }

    [Test]
    public async Task CreateTree_WhenChildHasAnEstimate_ShouldStoreIt()
    {
        var (store, project) = await ArrangeAsync(tokens: true);
        var task = new WorkItemTreeCreate.Node(WorkItemTypeId.Task, "Task", new() { EstimateTokens = new(60_000) }, []);
        var story = new WorkItemTreeCreate.Node(WorkItemTypeId.Story, "Story", null, [task]);

        var tree = await ((IWorkItemTreeWriter)store).CreateTreeAsync(new(project.ProjectId, null, [story]), WriteOptions.User);

        var child = tree.Items.ShouldHaveSingleItem().Children.ShouldHaveSingleItem();
        (await store.GetAsync(child.Id)).EstimateTokens.ShouldBe(60_000);
    }

    [Test]
    public async Task Import_WhenRerunOverAnEstimatedItem_ShouldLeaveTheEstimate()
    {
        var (store, project) = await ArrangeAsync(tokens: true);
        var first = await store.ImportAsync(project.ProjectId, project.ImportJobId, Item(project, 2m), CancellationToken.None);
        var estimated = await PatchAsync(store, first.Id, first.Revision, new() { EstimateTokens = new(60_000) });

        var again = await store.ImportAsync(project.ProjectId, project.ImportJobId, Item(project, 3m), CancellationToken.None);

        // Points changed, so the re-run writes history for the estimate to be absent from.
        again.Revision.ShouldBeGreaterThan(estimated.Revision);
        (await store.GetAsync(first.Id)).EstimateTokens.ShouldBe(60_000);
        var written = (await store.GetRevisionsAsync(first.Id)).Where(r => r.Rev > estimated.Revision);
        written.SelectMany(r => r.Changes).Select(c => c.Field).ShouldNotContain(FieldIds.EstimateTokens);
    }

    [Test]
    public async Task PatchMany_WhenStaleInTokenProject_ShouldGiveEachTheirEstimateInTheConflict()
    {
        var (store, project) = await ArrangeAsync(tokens: true);
        var story = await CreateAsync(store, project, WorkItemTypeId.Story, "Story");
        var other = await CreateAsync(store, project, WorkItemTypeId.Story, "Other");
        await PatchAsync(store, story.Id, 1, new() { EstimateTokens = new(60_000) });
        await PatchAsync(store, other.Id, 1, new() { EstimateTokens = new(5_000) });

        var outcome = await store.PatchManyAsync(
            [(other.Id, new(1, new() { EstimateTokens = new(2) })), (story.Id, new(1, new() { EstimateTokens = new(1) }))], WriteOptions.User);

        outcome.Conflicts.ShouldNotBeNull().Select(c => (c.Current.Id, c.Current.Tokens?.Own, c.Current.Points))
            .ShouldBe([(other.Id, 5_000L, null), (story.Id, 60_000L, null)]);
    }

    [Test]
    public async Task WriteBatch_WhenSeveralRowsStaleInTokenProject_ShouldGiveEachItsOwnTokensInRequestOrder()
    {
        var (store, project) = await ArrangeAsync(tokens: true);
        var first = await CreateAsync(store, project, WorkItemTypeId.Story, "First");
        var live = await CreateAsync(store, project, WorkItemTypeId.Story, "Live");
        var second = await CreateAsync(store, project, WorkItemTypeId.Story, "Second");
        var third = await CreateAsync(store, project, WorkItemTypeId.Story, "Third");
        await PatchAsync(store, first.Id, 1, new() { EstimateTokens = new(60_000) });
        await PatchAsync(store, second.Id, 1, new() { EstimateTokens = new(5_000) });
        await PatchAsync(store, third.Id, 1, new() { EstimateTokens = new(700) });

        var outcome = await ((IWorkItemBatchWriter)store).WriteBatchAsync(
            [.. new[] { third, live, first, second }.Select(i => new BatchWrite(i.Id, 1, new() { EstimateTokens = new(1) }, null))],
            WriteOptions.User with { Bulk = true });

        outcome.Written.ShouldHaveSingleItem().Id.ShouldBe(live.Id);
        outcome.Stale.Select(c => (c.Current.Id, c.Current.Tokens?.Own)).ShouldBe([(third.Id, 700L), (first.Id, 60_000L), (second.Id, 5_000L)]);
    }

    [Test]
    public async Task Patch_WhenStale_ShouldLabelTheirEstimateChanges()
    {
        var (store, project) = await ArrangeAsync(tokens: true);
        var story = await CreateAsync(store, project, WorkItemTypeId.Story, "Story");
        await PatchAsync(store, story.Id, 1, new() { EstimateTokens = new(60_000) });
        await PatchAsync(store, story.Id, 2, new() { EstimateTokens = new(null) });

        var outcome = await store.PatchAsync(story.Id, new(1, new() { EstimateTokens = new(1) }), WriteOptions.User);

        outcome.Conflict.ShouldNotBeNull().TheirChanges.SelectMany(r => r.Changes).Select(c => (c.FromLabel, c.ToLabel))
            .ShouldBe([("60k", null), (null, "60k")]);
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
