using Microsoft.Extensions.Configuration;
using ShipLean.Application.Features.Backups.Config;
using ShipLean.Application.Features.Backups.Runs;
using ShipLean.Application.Storage;
using ShipLean.Backups;

namespace ShipLean.Application.Features.Backups.Package;

// The saved backup settings, decrypted, for one run. Null when nothing was ever saved. The Backups tab writes the row
// whole (destination, cron, passphrase), so a row with any of them missing is corrupt.
public sealed class ShipLeanBackupConfigReader(BackupSettingsRows rows, BackupSecrets secrets, BlobStoreChoice blobStore, IConfiguration configuration)
    : IBackupConfigReader
{
    public async Task<BackupConfig?> ReadAsync(CancellationToken cancellationToken)
    {
        var row = await rows.ReadAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }
        if (row.Provider is null || row.Destination is null || row.Passphrase is null)
        {
            throw new InvalidOperationException("The saved backup settings have no destination or passphrase.");
        }

        var stored = BackupStoredDestination.Parse(row.Destination);
        var secretKey = row.DestinationSecret is null ? null : secrets.Unprotect(row.DestinationSecret);
        return new BackupConfig(
            row.Enabled,
            new BackupDestinationConfig(
                row.Provider,
                new S3DestinationConfig(stored.Region, stored.EndpointUrl, stored.Bucket, stored.Prefix, stored.ForcePathStyle, stored.AccessKeyId, secretKey)),
            row.Cron,
            row.KeepCount,
            // Attachments kept in the app's own database are in its dump already.
            row.IncludeAttachments && !BackupAttachmentStore.InDatabase(blobStore, configuration),
            secrets.Unprotect(row.Passphrase),
            row.PassphraseGeneration,
            row.UpdatedAt);
    }
}
