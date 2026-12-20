using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// A restore while the sweep of removed videos deletes bytes. The sweep deletes a blob under a lock on the file's rows and the restore takes the same lock, so
// either the restore sees the bytes gone and refuses, or the sweep sees the file live again and leaves it. The delete of one blob is held so the two overlap.
[TestFixture]
public class DemoAssetWriteSweepTests : DemoAssetWriteFixtureTests
{
    private HoldableBlobStore? _held;

    protected override IBlobStore BlobStore => _held ??= new HoldableBlobStore(Memory);

    private HoldableBlobStore Held => _held ?? throw new InvalidOperationException("The host has not started.");

    // Lets every delete through until a key is held: then the delete of that key says it has arrived and waits to be let go. The tests of the class share the
    // store, so each Hold starts anew: a signal left over from the test before would let the delete through.
    private sealed class HoldableBlobStore(InMemoryBlobStore inner) : IBlobStore
    {
        private TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private string? _key;

        public Task Arrived => _arrived.Task;

        public void Hold(string key)
        {
            _arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _key = key;
        }

        public void Release() => _release.TrySetResult();

        public Task<long> PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken) => inner.PutAsync(key, content, contentType, cancellationToken);

        public Task<BlobContent?> GetAsync(string key, CancellationToken cancellationToken) => inner.GetAsync(key, cancellationToken);

        public Task<Stream?> OpenAtAsync(string key, long offset, CancellationToken cancellationToken) => inner.OpenAtAsync(key, offset, cancellationToken);

        public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken) => inner.ExistsAsync(key, cancellationToken);

        public async Task DeleteAsync(string key, CancellationToken cancellationToken)
        {
            if (key == _key)
            {
                _arrived.TrySetResult();
                await _release.Task;
            }

            await inner.DeleteAsync(key, cancellationToken);
        }
    }

    // A clip, removed, whose removal is past the grace period of the sweep. Returns its asset id and its storage ref.
    private async Task<(Guid AssetId, string StorageRef)> RemovedClipAsync(string stem, TimeSpan removedAgo)
    {
        var name = UniqueName(stem);
        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name, "clip"), new FilePart($"{Guid.NewGuid():N}.mp4", "video/mp4", [1, 2, 3])));
        var asset = list.Assets.Single(a => a.Name == name);
        await ReadListAsync(await SendAsync(TestUser.Joel, HttpMethod.Delete, AssetsPath(null, asset.Id)));
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "UPDATE attachment SET archived_at = now() - @removedAgo WHERE id = (SELECT attachment_id FROM demo_asset WHERE id = @id)", new { removedAgo, id = asset.Id });
        var storageRef = await connection.QuerySingleAsync<string>(
            "SELECT a.storage_ref FROM demo_asset d JOIN attachment a ON a.id = d.attachment_id WHERE d.id = @id", new { id = asset.Id });
        return (asset.Id, storageRef);
    }

    private async Task<bool> AssetLiveAsync(Guid assetId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<bool>("SELECT archived_at IS NULL FROM demo_asset WHERE id = @assetId", new { assetId });
    }

    // The number of restores of this database waiting for a row lock.
    private static async Task<long> WaitingRestoresAsync(NpgsqlConnection connection)
        => await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%FROM demo_asset d JOIN attachment a%'");

    private Task<int> SweepAsync() => Host.Services.GetRequiredService<ArchivedVideoSweeper>().SweepAsync(CancellationToken.None);

    [Test]
    public async Task Restore_WhenTheSweepIsDeletingItsBytes_ShouldWaitAndThenRefuseBecauseTheFileIsGone()
    {
        var (assetId, storageRef) = await RemovedClipAsync("Sweep first", TimeSpan.FromHours(2));
        Held.Hold(storageRef);
        var sweep = SweepAsync();
        await Held.Arrived;

        var restore = SendAsync(TestUser.Joel, HttpMethod.Post, AssetsPath(null, assetId, "restore"));
        await using var connection = await OpenDatabaseAsync();
        using var arrived = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (await WaitingRestoresAsync(connection) == 0 && !restore.IsCompleted)
        {
            arrived.Token.ThrowIfCancellationRequested();
        }

        var waited = await WaitingRestoresAsync(connection);
        Held.Release();
        var deleted = await sweep;
        using var response = await restore;

        waited.ShouldBe(1);
        deleted.ShouldBe(1);
        var refusal = await RefusalOfAsync(response, HttpStatusCode.NotFound);
        refusal.Error.ShouldBe("That file has been deleted, so it can't be restored.");
        (await AssetLiveAsync(assetId)).ShouldBeFalse();
        (await Memory.ExistsAsync(storageRef, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task Sweep_WhenAnotherDueClipIsRestoredWhileTheFirstIsDeleted_ShouldLeaveTheRestoredOneLiveWithItsBytes()
    {
        var (_, firstRef) = await RemovedClipAsync("Sweep older", TimeSpan.FromHours(3));
        var (secondId, secondRef) = await RemovedClipAsync("Sweep newer", TimeSpan.FromHours(2));
        Held.Hold(firstRef);
        var sweep = SweepAsync();
        await Held.Arrived;

        using var restored = await SendAsync(TestUser.Joel, HttpMethod.Post, AssetsPath(null, secondId, "restore"));
        var sweptDuringTheRestore = sweep.IsCompleted;
        Held.Release();
        var deleted = await sweep;

        sweptDuringTheRestore.ShouldBeFalse();
        restored.StatusCode.ShouldBe(HttpStatusCode.OK);
        deleted.ShouldBe(1);
        (await AssetLiveAsync(secondId)).ShouldBeTrue();
        (await Memory.ExistsAsync(secondRef, CancellationToken.None)).ShouldBeTrue();
        (await Memory.ExistsAsync(firstRef, CancellationToken.None)).ShouldBeFalse();
    }
}
