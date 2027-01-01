using Dapper;
using Npgsql;
using ShipLean.TestSupport;

namespace ShipLean.WebApi.Tests.Backups;

// A manual run arranged with SQL, without the code that makes runs. While it is in progress it holds the advisory lock a
// running instance holds, by its literal numbers and on a session of its own.
internal sealed class BackupRunRows : IAsyncDisposable
{
    // pg_try_advisory_lock(0x424B5550, 1).
    private const string LockSql = "SELECT pg_try_advisory_lock(1112233296, 1)";
    private const string UnlockSql = "SELECT pg_advisory_unlock(1112233296, 1)";

    private const string StartSql =
        """
        INSERT INTO backup_run (id, trigger, state, started_at, started_by, passphrase_generation, host, destination_id)
        VALUES (@id, 'manual', 'running', @now, @userId, 1, 'test-host', 'destination')
        """;

    private const string SucceedSql =
        """
        UPDATE backup_run
        SET state = 'succeeded', finished_at = @now, database_object_key = 'shiplean/database/one.dump.slbk', database_bytes = 10,
            attachments_copied = 0, attachments_bytes = 0
        WHERE id = @id AND state = 'running'
        """;

    private const string FailSql = "UPDATE backup_run SET state = 'failed', finished_at = @now, error = @error WHERE id = @id AND state = 'running'";

    private readonly NpgsqlConnection _session;
    private readonly TimeProvider _clock;
    private readonly Guid _id;

    private BackupRunRows(NpgsqlConnection session, TimeProvider clock, Guid id)
    {
        _session = session;
        _clock = clock;
        _id = id;
    }

    public static async Task<BackupRunRows> StartManualAsync(string connectionString, TimeProvider clock)
    {
        // Unpooled, so closing it ends the session and frees the lock even when the unlock never ran.
        var session = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        await session.OpenAsync();
        (await session.ExecuteScalarAsync<bool>(LockSql)).ShouldBeTrue("another session holds the backup lock");
        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        await session.ExecuteAsync(StartSql, new { id, now, userId = SeedIds.Users.Joel });
        return new BackupRunRows(session, clock, id);
    }

    // False when the run is no longer running.
    public async Task<bool> SucceedAsync()
        => await _session.ExecuteAsync(SucceedSql, new { id = _id, now = _clock.GetUtcNow() }) == 1;

    // False when the run is no longer running.
    public async Task<bool> FailAsync(string error)
        => await _session.ExecuteAsync(FailSql, new { id = _id, now = _clock.GetUtcNow(), error }) == 1;

    // Unlocks before closing: closing alone frees the lock only once the server notices the session ended.
    public async ValueTask DisposeAsync()
    {
        await _session.ExecuteAsync(UnlockSql);
        await _session.DisposeAsync();
    }
}
