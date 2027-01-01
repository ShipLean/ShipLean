using ShipLean.Application.Features.Backups.Engine;
using ShipLean.Backups;
using ShipLean.Contracts.Blobs;

namespace ShipLean.Application.Features.Backups.Package;

// The attachments in the active blob store, as the files a backup copies.
public sealed class ShipLeanBackupFiles(IBlobInventory inventory, IBlobStore blobs) : IBackupFileSource
{
    public BackupFileRules Rules { get; } = new(ShipLeanBackups.FilesMode);

    public IAsyncEnumerable<BackupFile> ListAsync(CancellationToken cancellationToken)
        => inventory.ListKeysAsync(cancellationToken).Select(key => new BackupFile(key));

    // A backup keeps the copy of a blob that is gone.
    public IAsyncEnumerable<string> ListDeletedAsync(CancellationToken cancellationToken) => AsyncEnumerable.Empty<string>();

    public async Task<BackupFileContent?> OpenAsync(string key, CancellationToken cancellationToken)
    {
        var blob = await blobs.GetAsync(key, cancellationToken);
        return blob is null ? null : new BackupFileContent(blob.Content, blob.ContentType);
    }
}
