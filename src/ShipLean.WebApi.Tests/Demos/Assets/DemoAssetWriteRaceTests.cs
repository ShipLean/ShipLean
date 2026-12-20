using System.Net;
using Dapper;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts.Blobs;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// Two admins save one name at the same moment. Both are held inside the blob store, after each has passed the name check and before either has written its
// rows, then let go together, so the unique index on the live name is what decides.
[TestFixture]
public class DemoAssetWriteRaceTests : DemoAssetWriteFixtureTests
{
    private GatedBlobStore? _gated;

    protected override IBlobStore BlobStore => _gated ??= new GatedBlobStore(Memory, 2);

    // Holds each put until `parties` puts are waiting, then lets them all through.
    private sealed class GatedBlobStore(InMemoryBlobStore inner, int parties) : IBlobStore
    {
        private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _waiting;

        public bool Armed { get; set; }

        // Gives up the wait, so a test whose second request never arrives fails instead of hanging.
        public void Abort() => _open.TrySetCanceled();

        public IReadOnlyList<int> KeysWhenOpened { get; private set; } = [];

        public async Task<long> PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
        {
            var size = await inner.PutAsync(key, content, contentType, cancellationToken);
            if (Armed)
            {
                if (Interlocked.Increment(ref _waiting) == parties)
                {
                    KeysWhenOpened = [inner.Keys.Count()];
                    _open.SetResult();
                }

                await _open.Task;
            }

            return size;
        }

        public Task<BlobContent?> GetAsync(string key, CancellationToken cancellationToken) => inner.GetAsync(key, cancellationToken);

        public Task<Stream?> OpenAtAsync(string key, long offset, CancellationToken cancellationToken) => inner.OpenAtAsync(key, offset, cancellationToken);

        public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken) => inner.ExistsAsync(key, cancellationToken);

        public Task DeleteAsync(string key, CancellationToken cancellationToken) => inner.DeleteAsync(key, cancellationToken);
    }

    [Test]
    public async Task Add_WhenTwoAdminsSaveOneNameAtOnce_ShouldKeepOneAssetAndOnlyTheWinnersBytes()
    {
        var name = UniqueName("Race");
        var gate = (GatedBlobStore)BlobStore;
        var baseline = Memory.Keys.Count();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var abort = timeout.Token.Register(gate.Abort);
        gate.Armed = true;

        var first = AddAsync(TestUser.Joel, Fields(name), new FilePart("one.mp3", "audio/mpeg", [1, 1, 1]));
        var second = AddAsync(TestUser.Joel, Fields(name.ToUpperInvariant()), new FilePart("two.mp3", "audio/mpeg", [2, 2, 2, 2]));
        using var responses = new CompositeResponses(await Task.WhenAll(first, second));
        gate.Armed = false;

        var winners = responses.All.Where(r => r.StatusCode == HttpStatusCode.OK).ToList();
        var losers = responses.All.Where(r => r.StatusCode == HttpStatusCode.Conflict).ToList();
        winners.Count.ShouldBe(1);
        losers.Count.ShouldBe(1);
        var refusal = await ApiClient.ReadApiErrorAsync(losers[0]);
        refusal.Code.ShouldBe("conflict");
        refusal.Field.ShouldBe("name");
        gate.KeysWhenOpened.ShouldBe([baseline + 2]);
        (await ListAsync()).Assets.Count(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)).ShouldBe(1);
        Memory.Keys.Count().ShouldBe(baseline + 1);
        await using var connection = await OpenDatabaseAsync();
        var kept = await connection.QuerySingleAsync<(string StorageRef, long Size)>(
            "SELECT a.storage_ref, a.size_bytes FROM demo_asset d JOIN attachment a ON a.id = d.attachment_id WHERE lower(d.name) = lower(@name)", new { name });
        Memory.Keys.ShouldContain(kept.StorageRef);
        var blob = await Memory.GetAsync(kept.StorageRef, CancellationToken.None);
        using var bytes = new MemoryStream();
        await blob!.Content.CopyToAsync(bytes);
        bytes.Length.ShouldBe(kept.Size);
    }

    private sealed class CompositeResponses(HttpResponseMessage[] all) : IDisposable
    {
        public IReadOnlyList<HttpResponseMessage> All => all;

        public void Dispose()
        {
            foreach (var response in all)
            {
                response.Dispose();
            }
        }
    }
}
