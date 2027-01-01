using Microsoft.Extensions.Configuration;
using ShipLean.Application.Features.Backups.Cli;
using ShipLean.Application.Storage;
using ShipLean.Backups;
using ShipLean.Backups.Testing.Copying;

namespace ShipLean.WebApi.Tests.Backups.Cli;

// The package's contract for a restore target, on the folder blob store as restore-blobs opens it.
[TestFixture]
public sealed class ShipLeanFileTargetContractTests : BackupFileTargetContract
{
    private string _root = null!;
    private ShipLeanFileTarget _target = null!;

    [OneTimeSetUp]
    public void OpenTarget()
    {
        _root = Path.Combine(Path.GetTempPath(), $"shiplean-target-test-{Guid.NewGuid():N}");
        var settings = new Dictionary<string, string?> { [BlobStoreServices.RootKey] = _root };
        _target = ShipLeanFileTarget.Open(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
    }

    [OneTimeTearDown]
    public async Task CloseTarget()
    {
        await _target.DisposeAsync();
        Directory.Delete(_root, recursive: true);
    }

    protected override IBackupFileTarget Create() => _target;

    protected override async Task<BackupFileContent?> ReadAsync(IBackupFileTarget target, string key)
    {
        var blob = await new LocalDiskBlobStore(_root).GetAsync(key, CancellationToken.None);
        return blob is null ? null : new BackupFileContent(blob.Content, blob.ContentType);
    }
}
