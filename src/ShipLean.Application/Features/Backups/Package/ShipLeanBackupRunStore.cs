using System.Data;
using Dapper;
using Npgsql;
using ShipLean.Backups;

namespace ShipLean.Application.Features.Backups.Package;

// The package's run log over backup_run. The table has no column for FilesMissing, so it reads back as 0, and ShipLean's
// only file source fails a run on a file it can't read. RequestedBy is an app_user id.
public sealed class ShipLeanBackupRunStore(NpgsqlDataSource dataSource) : IBackupRunStore
{
    private const string Columns =
        """
        id AS Id, trigger AS Trigger, state AS State, scheduled_for AS ScheduledFor, started_at AS StartedAt, finished_at AS FinishedAt,
        started_by AS StartedBy, passphrase_generation AS PassphraseGeneration, database_object_key AS DatabaseObjectKey,
        database_bytes AS DatabaseBytes, attachments_copied AS FilesCopied, attachments_bytes AS FilesBytes, 0 AS FilesMissing,
        error AS Error, pruned_at AS PrunedAt, host AS Host, destination_id AS DestinationId
        """;

    private const string InsertColumns =
        """
        id, trigger, state, scheduled_for, started_at, finished_at, started_by, passphrase_generation, database_object_key,
        database_bytes, attachments_copied, attachments_bytes, error, pruned_at, host, destination_id
        """;

    // The casts are for the INSERT ... SELECT below, where Postgres can't take a parameter's type from its column.
    private const string InsertValues =
        """
        @Id, @Trigger, @State, @ScheduledFor::timestamptz, @StartedAt, @FinishedAt::timestamptz, @StartedBy::uuid, @PassphraseGeneration,
        @DatabaseObjectKey::text, @DatabaseBytes::bigint, @FilesCopied::integer, @FilesBytes::bigint, @Error::text, @PrunedAt::timestamptz,
        @Host, @DestinationId::text
        """;

    // No unique index allows only one running row, so the check and the insert need the table to themselves: this mode
    // conflicts with itself and with every write, and lets reads go on.
    private const string LockSql = "LOCK TABLE backup_run IN SHARE ROW EXCLUSIVE MODE";

    private const string TryAddSql =
        """
        WITH found AS (
            SELECT EXISTS (SELECT 1 FROM backup_run WHERE trigger = 'scheduled' AND scheduled_for = @ScheduledFor::timestamptz) AS occurrence,
                   EXISTS (SELECT 1 FROM backup_run WHERE state = 'running') AS busy),
        added AS (
            INSERT INTO backup_run (
        """ + InsertColumns + ") SELECT " + InsertValues +
        """
         FROM found WHERE NOT found.occurrence AND NOT found.busy)
        SELECT occurrence, busy FROM found
        """;

    private const string SkipSql =
        "INSERT INTO backup_run (" + InsertColumns + ") VALUES (" + InsertValues + ") ON CONFLICT (scheduled_for) WHERE trigger = 'scheduled' DO NOTHING";

    // The outer pruned_at check is what keeps two claims at the same moment from both returning a row.
    private const string ClaimPruneSql =
        """
        UPDATE backup_run SET pruned_at = @now
        WHERE pruned_at IS NULL
          AND id IN (
            SELECT id FROM backup_run
            WHERE destination_id = @destinationId AND state IN ('succeeded', 'failed')
              AND database_object_key IS NOT NULL AND pruned_at IS NULL
            ORDER BY started_at DESC, id DESC
            OFFSET @keepCount)
          AND id IS DISTINCT FROM (
            SELECT id FROM backup_run
            WHERE destination_id = @destinationId AND state = 'succeeded'
              AND database_object_key IS NOT NULL AND pruned_at IS NULL
            ORDER BY started_at DESC, id DESC
            LIMIT 1)
        RETURNING
        """ + " " + Columns;

    private const string RecentSql =
        "SELECT " + Columns + " FROM backup_run WHERE state <> 'skipped' ORDER BY started_at DESC, id DESC LIMIT @count";

    private const string LastSuccessSql =
        "SELECT " + Columns + " FROM backup_run WHERE state = 'succeeded' ORDER BY started_at DESC, id DESC LIMIT 1";

    public async Task<IReadOnlyList<Guid>> RunningAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var ids = await connection.QueryAsync<Guid>(new CommandDefinition(
            "SELECT id FROM backup_run WHERE state = 'running'", cancellationToken: cancellationToken));
        return [.. ids];
    }

    public Task<int> CloseAbandonedAsync(IReadOnlyList<Guid> ids, string error, DateTimeOffset now, CancellationToken cancellationToken)
        => ExecuteAsync(
            "UPDATE backup_run SET state = 'failed', finished_at = @now, error = @error WHERE id = ANY(@ids) AND state = 'running'",
            new { ids = ids.ToArray(), error, now = now.ToUniversalTime() }, cancellationToken);

    public async Task<BackupRefusal?> TryAddRunningAsync(BackupRun run, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        // Read committed: the statement after the lock sees what the holder before it wrote.
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(LockSql, transaction: transaction, cancellationToken: cancellationToken));
        var found = await connection.QuerySingleAsync<Found>(new CommandDefinition(
            TryAddSql, Parameters(run), transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        if (found.Occurrence)
        {
            return BackupRefusal.OccurrenceTaken;
        }

        return found.Busy ? BackupRefusal.Busy : null;
    }

    public async Task<bool> RecordDatabaseAsync(Guid id, string objectKey, long bytes, CancellationToken cancellationToken)
        => await ExecuteAsync(
            "UPDATE backup_run SET database_object_key = @objectKey, database_bytes = @bytes WHERE id = @id AND state = 'running'",
            new { id, objectKey, bytes }, cancellationToken) == 1;

    public async Task<bool> SucceedAsync(Guid id, BackupOutcome outcome, DateTimeOffset now, CancellationToken cancellationToken)
        => await ExecuteAsync(
            """
            UPDATE backup_run SET state = 'succeeded', finished_at = @now, attachments_copied = @FilesCopied, attachments_bytes = @FilesBytes
            WHERE id = @id AND state = 'running'
            """,
            new { id, now = now.ToUniversalTime(), outcome.FilesCopied, outcome.FilesBytes }, cancellationToken) == 1;

    public async Task<bool> FailAsync(Guid id, string error, DateTimeOffset now, CancellationToken cancellationToken)
        => await ExecuteAsync(
            "UPDATE backup_run SET state = 'failed', finished_at = @now, error = @error WHERE id = @id AND state = 'running'",
            new { id, error, now = now.ToUniversalTime() }, cancellationToken) == 1;

    public Task<IReadOnlyList<BackupRun>> ClaimPruneAsync(string destinationId, int keepCount, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(keepCount);
        return QueryAsync(ClaimPruneSql, new { destinationId, keepCount, now = now.ToUniversalTime() }, cancellationToken);
    }

    public Task<IReadOnlyList<BackupRun>> RecentAsync(int count, CancellationToken cancellationToken)
        => QueryAsync(RecentSql, new { count }, cancellationToken);

    public async Task<BackupRun?> LastSuccessAsync(CancellationToken cancellationToken)
        => (await QueryAsync(LastSuccessSql, null, cancellationToken)).SingleOrDefault();

    public async Task<DateTimeOffset?> LatestOccurrenceAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<DateTimeOffset?>(new CommandDefinition(
            "SELECT max(scheduled_for) FROM backup_run WHERE trigger = 'scheduled'", cancellationToken: cancellationToken));
    }

    public Task RecordSkippedAsync(BackupRun skipped, CancellationToken cancellationToken)
        => ExecuteAsync(SkipSql, Parameters(skipped), cancellationToken);

    private static object Parameters(BackupRun run) => new
    {
        run.Id,
        Trigger = Wire(run.Trigger),
        State = Wire(run.State),
        ScheduledFor = run.ScheduledFor?.ToUniversalTime(),
        StartedAt = run.StartedAt.ToUniversalTime(),
        FinishedAt = run.FinishedAt?.ToUniversalTime(),
        StartedBy = run.RequestedBy is null ? (Guid?)null : Guid.Parse(run.RequestedBy),
        run.PassphraseGeneration,
        run.DatabaseObjectKey,
        run.DatabaseBytes,
        run.FilesCopied,
        run.FilesBytes,
        run.Error,
        PrunedAt = run.PrunedAt?.ToUniversalTime(),
        run.Host,
        run.DestinationId,
    };

    // The text the trigger and state columns hold. The table has no queued state, and ShipLean queues no runs.
    private static string Wire(BackupTriggerKind trigger) => trigger switch
    {
        BackupTriggerKind.Scheduled => "scheduled",
        BackupTriggerKind.Manual => "manual",
        _ => throw new ArgumentOutOfRangeException(nameof(trigger), trigger, null),
    };

    private static string Wire(BackupRunState state) => state switch
    {
        BackupRunState.Running => "running",
        BackupRunState.Succeeded => "succeeded",
        BackupRunState.Failed => "failed",
        BackupRunState.Skipped => "skipped",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };

    private async Task<int> ExecuteAsync(string sql, object parameters, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
    }

    private async Task<IReadOnlyList<BackupRun>> QueryAsync(string sql, object? parameters, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Row>(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
        return [.. rows.Select(row => row.ToRun())];
    }

    private sealed record Found(bool Occurrence, bool Busy);

    private sealed record Row(
        Guid Id,
        string Trigger,
        string State,
        DateTimeOffset? ScheduledFor,
        DateTimeOffset StartedAt,
        DateTimeOffset? FinishedAt,
        Guid? StartedBy,
        int PassphraseGeneration,
        string? DatabaseObjectKey,
        long? DatabaseBytes,
        int? FilesCopied,
        long? FilesBytes,
        int FilesMissing,
        string? Error,
        DateTimeOffset? PrunedAt,
        string Host,
        string? DestinationId)
    {
        public BackupRun ToRun() => new(
            Id, Enum.Parse<BackupTriggerKind>(Trigger, ignoreCase: true), Enum.Parse<BackupRunState>(State, ignoreCase: true), ScheduledFor,
            StartedAt, FinishedAt, StartedBy?.ToString(), PassphraseGeneration, DatabaseObjectKey, DatabaseBytes, FilesCopied, FilesBytes,
            FilesMissing, Error, PrunedAt, Host, DestinationId);
    }
}
