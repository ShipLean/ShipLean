using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Fakes.WorkItems;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Contracts.WorkItems;
using static ShipLean.TestSupport.Contracts.WorkItems.WorkItemContractSupport;

namespace ShipLean.WebApi.Tests.WorkItems.Store;

// A stale write answers on the connection its transaction holds: with a pool of one, a second connection is never free.
[TestFixture]
public class WorkItemStoreOneConnectionTests
{
    private PostgresWorkItemStoreArrangement _arrangement = null!;
    private NpgsqlDataSource _one = null!;

    [OneTimeSetUp]
    public async Task CreateDatabase()
    {
        _arrangement = await PostgresWorkItemStoreArrangement.CreateAsync();
        var builder = new NpgsqlConnectionStringBuilder(DatabaseServices.PinUtc(_arrangement.Database.ConnectionString)) { MaxPoolSize = 1, Timeout = 2, Pooling = true };
        _one = NpgsqlDataSource.Create(builder.ConnectionString);
    }

    [OneTimeTearDown]
    public async Task DropDatabase()
    {
        await _one.DisposeAsync();
        await _arrangement.DisposeAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Patch_WhenStaleAndPoolOfOne_ShouldGiveTheConflict(bool tokens)
    {
        var (store, item) = await ArrangeChangedItemAsync(tokens);

        var outcome = await store.PatchAsync(item, new WorkItemPatch(1, new() { Title = new("Mine") }), WriteOptions.User);

        outcome.Conflict.ShouldNotBeNull().Current.Id.ShouldBe(item);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task WriteBatch_WhenStaleAndPoolOfOne_ShouldGiveTheConflict(bool tokens)
    {
        var (store, item) = await ArrangeChangedItemAsync(tokens);

        var outcome = await ((IWorkItemBatchWriter)store).WriteBatchAsync(
            [new(item, 1, new() { Title = new("Mine") }, null)], WriteOptions.User with { Bulk = true });

        outcome.Stale.ShouldHaveSingleItem().Current.Id.ShouldBe(item);
    }

    // A story at revision 2, so a write that expects revision 1 is stale.
    private async Task<(IWorkItemStore Store, Guid Item)> ArrangeChangedItemAsync(bool tokens)
    {
        var store = _arrangement.CreateStore(new PassThroughWorkItemRules(), Actor, _one);
        var project = await _arrangement.ArrangeProjectAsync();
        if (tokens)
        {
            await using var connection = await _arrangement.Database.OpenAsync();
            await ProjectEstimates.UseTokensAsync(connection, project.ProjectId);
        }

        var story = await CreateAsync(store, project, WorkItemTypeId.Story, "Story");
        Written(await store.PatchAsync(story.Id, new WorkItemPatch(1, new() { Title = new("Theirs") }), WriteOptions.User));
        return (store, story.Id);
    }
}
