using ShipLean.Application.Database;
using ShipLean.Application.Features.Backups.Engine;
using ShipLean.Application.Features.Backups.Package;
using ShipLean.Application.Storage;
using ShipLean.Application.Storage.Inventory;
using ShipLean.Backups;
using ShipLean.Backups.Testing.Copying;
using ShipLean.Contracts.Blobs;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport.Storage;

namespace ShipLean.WebApi.Tests.Backups.Package;

// The package's file source contract over each blob store, empty for each test. A backup neither versions attachments
// nor removes their copies, so the source says both.
[TestFixture(BlobStoreKind.File)]
[TestFixture(BlobStoreKind.Postgres)]
[TestFixture(BlobStoreKind.S3)]
public class ShipLeanBackupFilesContractTests(BlobStoreKind kind) : BackupFileSourceContract
{
    private readonly List<Func<ValueTask>> _cleanUps = [];
    private IBlobStore _store = null!;
    private ShipLeanBackupFiles _source = null!;

    protected override IBackupFileSource Source => _source;

    protected override bool HasVersions => false;

    protected override bool HasDeletes => false;

    [SetUp]
    public async Task CreateStore()
    {
        IBlobInventory inventory;
        switch (kind)
        {
            case BlobStoreKind.File:
                var root = Path.Combine(Path.GetTempPath(), $"shiplean-backup-files-{Guid.NewGuid():N}");
                Directory.CreateDirectory(root);
                _cleanUps.Add(() =>
                {
                    Directory.Delete(root, recursive: true);
                    return ValueTask.CompletedTask;
                });
                (_store, inventory) = (new LocalDiskBlobStore(root), new LocalDiskBlobInventory(root));
                break;
            case BlobStoreKind.Postgres:
                var database = await FreshDatabase.CreateAsync(includeSeed: false);
                var pinned = DatabaseServices.PinUtc(database.ConnectionString);
                PostgresBlobStore.ApplySchema(pinned);
                var postgresStore = new PostgresBlobStore(pinned);
                var postgresInventory = new PostgresBlobInventory(pinned);
                _cleanUps.AddRange([postgresInventory.DisposeAsync, postgresStore.DisposeAsync, database.DisposeAsync]);
                (_store, inventory) = (postgresStore, postgresInventory);
                break;
            default:
                var bucket = await S3Server.NewBucketAsync();
                var s3Store = new S3BlobStore(bucket);
                var s3Inventory = new S3BlobInventory(bucket);
                _cleanUps.Add(() =>
                {
                    s3Store.Dispose();
                    s3Inventory.Dispose();
                    return ValueTask.CompletedTask;
                });
                (_store, inventory) = (s3Store, s3Inventory);
                break;
        }

        _source = new ShipLeanBackupFiles(inventory, _store);
    }

    [TearDown]
    public async Task DropStore()
    {
        foreach (var cleanUp in _cleanUps)
        {
            await cleanUp();
        }

        _cleanUps.Clear();
    }

    protected override Task AddAsync(string key, Stream content, string contentType)
        => _store.PutAsync(key, content, contentType, CancellationToken.None);

    protected override Task ReplaceAsync(string key, Stream content, string contentType)
        => throw new NotSupportedException("HasVersions is false.");

    protected override Task DeleteAsync(string key) => throw new NotSupportedException("HasDeletes is false.");
}
