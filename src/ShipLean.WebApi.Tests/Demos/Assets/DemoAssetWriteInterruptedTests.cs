using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// A save whose commit is interrupted: the request is cancelled while the commit waits. From the moment the commit starts the rows may be saved, so the new file stays: a stray
// file is better than an asset without one. The commit is held by a deferred constraint trigger that waits for an advisory lock the test holds, so no time is waited for.
[TestFixture]
public class DemoAssetWriteInterruptedTests : DemoAssetWriteFixtureTests
{
    private const long LockKey = 7319;

    private static readonly byte[] NewBytes = [4, 4, 4, 4, 4];

    private static async Task HoldCommitsAsync(NpgsqlConnection holder)
    {
        await holder.ExecuteAsync(
            """
            CREATE FUNCTION wait_for_test_lock() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_advisory_xact_lock(7319); RETURN NULL; END $$;
            CREATE CONSTRAINT TRIGGER wait_for_test_lock AFTER INSERT OR UPDATE ON demo_asset DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION wait_for_test_lock();
            """);
        await holder.ExecuteAsync("SELECT pg_advisory_lock(@LockKey)", new { LockKey });
    }

    private static async Task ReleaseCommitsAsync(NpgsqlConnection holder)
    {
        await holder.ExecuteAsync("SELECT pg_advisory_unlock(@LockKey)", new { LockKey });
        await holder.ExecuteAsync("DROP TRIGGER IF EXISTS wait_for_test_lock ON demo_asset; DROP FUNCTION IF EXISTS wait_for_test_lock();");
    }

    // The number of commits of this database waiting for the lock.
    private static async Task<long> WaitingAsync(NpgsqlConnection holder)
        => await holder.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted AND objid = @LockKey AND database = (SELECT oid FROM pg_database WHERE datname = current_database())",
            new { LockKey });

    private static async Task UntilWaitingAsync(NpgsqlConnection holder, CancellationToken cancellationToken)
    {
        // Each query is a round trip, so the loop is paced by the database; the token ends it if the save never arrives.
        while (await WaitingAsync(holder) == 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    // A cancel reaches the backend in milliseconds. Where the commit is cancelled the waiter is gone by then; the bound only ends the wait where it is not.
    private static async Task UntilCancelledOrGivenUpAsync(NpgsqlConnection holder, Task save)
    {
        using var giveUp = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            while (await WaitingAsync(holder) > 0 && !save.IsCompleted)
            {
                giveUp.Token.ThrowIfCancellationRequested();
            }
        }
        catch (OperationCanceledException)
        {
            // The commit is still waiting: it was not cancelled.
        }
    }

    private async Task<bool> BytesExistAsync(Guid assetId, byte[] expected)
    {
        await using var connection = await OpenDatabaseAsync();
        var storageRef = await connection.QuerySingleAsync<string>(
            "SELECT a.storage_ref FROM demo_asset d JOIN attachment a ON a.id = d.attachment_id WHERE d.id = @assetId", new { assetId });
        var blob = await Memory.GetAsync(storageRef, CancellationToken.None);
        if (blob is null)
        {
            return false;
        }

        using var copy = new MemoryStream();
        await blob.Content.CopyToAsync(copy);
        return copy.ToArray().SequenceEqual(expected);
    }

    [Test]
    public async Task Add_WhenTheRequestIsCancelledWhileTheCommitRuns_ShouldKeepTheAssetAndItsFile()
    {
        var name = UniqueName("Interrupted add");
        await using var holder = await OpenDatabaseAsync();
        await using var scope = Host.Services.CreateAsyncScope();
        var writes = scope.ServiceProvider.GetRequiredService<IDemoAssetWrites>();
        using var request = new CancellationTokenSource();
        await HoldCommitsAsync(holder);
        Guid assetId;
        try
        {
            var save = writes.AddAsync(Project, new DemoAssetFields(name, DemoAssetKind.Music, null, null), new DemoAssetUpload("held.mp3", "audio/mpeg", new MemoryStream(NewBytes)), null, request.Token);
            using var arrived = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await UntilWaitingAsync(holder, arrived.Token);
            await request.CancelAsync();
            await UntilCancelledOrGivenUpAsync(holder, save);
            await ReleaseCommitsAsync(holder);
            assetId = await save;
        }
        finally
        {
            await ReleaseCommitsAsync(holder);
        }

        (await ListAsync()).Assets.Single(a => a.Name == name).Id.ShouldBe(assetId);
        (await BytesExistAsync(assetId, NewBytes)).ShouldBeTrue();
    }

    [Test]
    public async Task Edit_WhenTheRequestIsCancelledWhileTheCommitRuns_ShouldKeepTheNewFile()
    {
        var name = UniqueName("Interrupted edit");
        var list = await ReadListAsync(await AddAsync(TestUser.Joel, Fields(name), Mp3()));
        var asset = list.Assets.Single(a => a.Name == name);
        await using var holder = await OpenDatabaseAsync();
        await using var scope = Host.Services.CreateAsyncScope();
        var writes = scope.ServiceProvider.GetRequiredService<IDemoAssetWrites>();
        using var request = new CancellationTokenSource();
        await HoldCommitsAsync(holder);
        try
        {
            var save = writes.EditAsync(Project, asset.Id, new DemoAssetFields(name, DemoAssetKind.Music, null, null), new DemoAssetUpload("held.mp3", "audio/mpeg", new MemoryStream(NewBytes)), null, request.Token);
            using var arrived = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await UntilWaitingAsync(holder, arrived.Token);
            await request.CancelAsync();
            await UntilCancelledOrGivenUpAsync(holder, save);
            await ReleaseCommitsAsync(holder);
            await save;
        }
        finally
        {
            await ReleaseCommitsAsync(holder);
        }

        (await ListAsync()).Assets.Single(a => a.Id == asset.Id).ContentUrl.ShouldNotBe(asset.ContentUrl);
        (await BytesExistAsync(asset.Id, NewBytes)).ShouldBeTrue();
    }
}
