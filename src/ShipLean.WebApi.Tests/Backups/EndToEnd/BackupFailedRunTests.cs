using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Backups.Engine;
using ShipLean.Contracts.Backups.Dtos;

namespace ShipLean.WebApi.Tests.Backups.EndToEnd;

// A run whose attachments fail still records its database copy, so pruning sees it, and never pushes out the last
// complete backup. The real app and job; only the list of attachments is the test's.
[TestFixture]
public class BackupFailedRunTests : BackupRoundTripFixture
{
    private const string GoneKey = "attachments/gone";

    private readonly ListedBlobs _listed = new();

    protected override Action<IServiceCollection> ConfigureTestServices => services => services.AddSingleton<IBlobInventory>(_listed);

    [Test]
    public async Task Run_WhenAttachmentsFail_ShouldRecordTheDumpAndPruneIt()
    {
        await SaveAsync("correct horse battery staple", keepCount: 1);
        var complete = await RunNowAsync();
        complete.State.ShouldBe(BackupRunState.Succeeded, complete.Error);
        _listed.Add(GoneKey);

        var first = await RunNowAsync();

        first.State.ShouldBe(BackupRunState.Failed);
        first.Error.ShouldNotBeNull().ShouldContain($"File '{GoneKey}'");
        first.DatabaseObjectKey.ShouldNotBeNull();
        first.DatabaseBytes.ShouldNotBeNull().ShouldBeGreaterThan(0);

        var second = await RunNowAsync();

        second.State.ShouldBe(BackupRunState.Failed);
        var settings = await SettingsWhereAsync(s => s.Runs.Single(r => r.Id == first.Id).Pruned);
        settings.Runs.Single(r => r.Id == complete.Id).Pruned.ShouldBeFalse();
        settings.Runs.Single(r => r.Id == second.Id).Pruned.ShouldBeFalse();
        string[] kept = [.. new[] { complete.DatabaseObjectKey!, second.DatabaseObjectKey! }.Order(StringComparer.Ordinal)];
        (await KeysWhenAsync($"{BackupPrefix}database/", kept)).ShouldBe(kept);
    }

    // Keys the backup is told to copy; none of them is in the blob store.
    private sealed class ListedBlobs : IBlobInventory
    {
        private readonly List<string> _keys = [];

        public void Add(string key) => _keys.Add(key);

        public async IAsyncEnumerable<string> ListKeysAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var key in _keys)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return key;
            }
            await Task.CompletedTask;
        }
    }
}
