using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Contracts.Blobs;

namespace ShipLean.Application.Features.WorkItemDetails.Attachments;

// SHIP-2338: a video is the one attachment type whose bytes go when its row is archived (sprint demos are re-delivered many times and
// live on YouTube); every other type keeps its blob. A video archived more than Grace ago has its blob deleted and every row on that
// storage_ref stamped blob_deleted_at; the rows stay. Grace lets a reader that is already streaming the file finish. A blob a live row
// still names is never deleted.
public sealed class ArchivedVideoSweeper(NpgsqlDataSource dataSource, IBlobStore blobs, TimeProvider clock, ILogger<ArchivedVideoSweeper> logger)
{
    public static readonly TimeSpan Grace = TimeSpan.FromHours(1);

    private const int BatchSize = 50;

    private sealed record Due(string StorageRef, long SizeBytes);

    private sealed record Locked(DateTimeOffset? ArchivedAt, DateTimeOffset? BlobDeletedAt);

    // The number of blobs deleted. Each blob is deleted under a lock on every row that names it: a restore takes the same lock, so it either runs first (the
    // rows are live when they are read here and the blob stays) or after (the rows are stamped and it refuses). A blob that is skipped is not counted, and it is no longer
    // due on the next pass (live, within grace or stamped), so a pass that deletes nothing ends the service's loop.
    public async Task<int> SweepAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var due = (await connection.QueryAsync<Due>(new CommandDefinition(
            """
            SELECT a.storage_ref AS StorageRef, max(a.size_bytes) AS SizeBytes
            FROM attachment a
            WHERE a.archived_at IS NOT NULL AND a.archived_at < @before AND a.blob_deleted_at IS NULL AND a.content_type LIKE 'video/%'
              AND NOT EXISTS (SELECT 1 FROM attachment l WHERE l.storage_ref = a.storage_ref AND l.archived_at IS NULL)
            GROUP BY a.storage_ref
            ORDER BY min(a.archived_at)
            LIMIT @limit
            """,
            new { before = clock.GetUtcNow() - Grace, limit = BatchSize }, cancellationToken: cancellationToken))).ToList();

        var deleted = new List<Due>();
        foreach (var video in due)
        {
            if (await DeleteIfStillDueAsync(connection, video.StorageRef, cancellationToken))
            {
                deleted.Add(video);
            }
        }

        if (deleted.Count > 0)
        {
            logger.LogInformation("Deleted {Count} archived video files, {Bytes} bytes", deleted.Count, deleted.Sum(v => v.SizeBytes));
        }

        return deleted.Count;
    }

    // Locks the rows of one blob and judges them as they are now (a plain SELECT ... FOR UPDATE reads the row again after a wait, a NOT EXISTS beside it does not).
    private async Task<bool> DeleteIfStillDueAsync(NpgsqlConnection connection, string storageRef, CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<Locked>(new CommandDefinition(
            "SELECT archived_at AS ArchivedAt, blob_deleted_at AS BlobDeletedAt FROM attachment WHERE storage_ref = @storageRef FOR UPDATE",
            new { storageRef }, transaction, cancellationToken: cancellationToken))).ToList();
        var before = clock.GetUtcNow() - Grace;
        if (rows.Count == 0 || rows.Any(r => r.ArchivedAt is null || r.ArchivedAt >= before || r.BlobDeletedAt is not null))
        {
            return false;
        }

        await blobs.DeleteAsync(storageRef, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE attachment SET blob_deleted_at = @now WHERE storage_ref = @storageRef AND blob_deleted_at IS NULL",
            new { now = clock.GetUtcNow(), storageRef }, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
