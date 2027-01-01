using System.Transactions;
using Dapper;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Backups.Package;
using ShipLean.Backups;
using ShipLean.Backups.Testing.Runs;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;

namespace ShipLean.WebApi.Tests.Backups.Package;

// The package's run store contract over backup_run. The seeded clone is for its users: started_by refers to one.
[TestFixture]
public class ShipLeanBackupRunStoreContractTests : BackupRunStoreContract
{
    private ClonedDatabase _database = null!;
    private NpgsqlDataSource _dataSource = null!;

    protected override string? RequestedBy => SeedIds.Users.Joel.ToString();

    protected override bool KeepsFilesMissing => false;

    [SetUp]
    public async Task CloneDatabase()
    {
        _database = await ShipLeanDatabase.CloneSeedAsync();
        _dataSource = NpgsqlDataSource.Create(DatabaseServices.PinUtc(_database.ConnectionString));
    }

    [TearDown]
    public async Task DropDatabase()
    {
        await _dataSource.DisposeAsync();
        await _database.DisposeAsync();
    }

    // A writer that takes no table lock, with its row not yet committed: an older instance starting the same occurrence during a
    // deploy, or the store recording it as skipped. The start has to wait for it and then see its row.
    [TestCase(false)]
    [TestCase(true)]
    public async Task TryAddRunning_WhenAnUncommittedWriterHasTheOccurrence_ShouldWaitAndRefuseOccurrenceTaken(bool skipped)
    {
        var store = await CreateAsync();
        var occurrence = At(-60);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var watcher = await _dataSource.OpenConnectionAsync(limit.Token);
        Task<BackupRefusal?> starting;

        // The connections opened inside the scope keep their writes uncommitted until it ends.
        using (var writer = new TransactionScope(
            TransactionScopeOption.Required,
            new TransactionOptions { IsolationLevel = System.Transactions.IsolationLevel.ReadCommitted },
            TransactionScopeAsyncFlowOption.Enabled))
        {
            if (skipped)
            {
                await store.RecordSkippedAsync(BackupRuns.Skipped(occurrence, Start), limit.Token);
            }
            else
            {
                await InsertAsAnOlderInstanceAsync(occurrence);
            }

            using (new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled))
            {
                starting = store.TryAddRunningAsync(BackupRuns.Scheduled(occurrence, At(1)), limit.Token);
            }

            while (!starting.IsCompleted && await WaitingForALockAsync(watcher) == 0)
            {
                limit.Token.ThrowIfCancellationRequested();
            }

            starting.IsCompleted.ShouldBeFalse("The start did not wait for the other writer.");
            writer.Complete();
        }

        (await starting).ShouldBe(BackupRefusal.OccurrenceTaken);
        (await CountRowsAsync(store)).ShouldBe(1);
    }

    protected override async Task<IBackupRunStore> CreateAsync()
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        await connection.ExecuteAsync("TRUNCATE backup_run");
        return new ShipLeanBackupRunStore(_dataSource);
    }

    protected override async Task<int> CountRowsAsync(IBackupRunStore store)
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        return await connection.ExecuteScalarAsync<int>("SELECT count(*)::int FROM backup_run");
    }

    private static Task<int> WaitingForALockAsync(NpgsqlConnection watcher) => watcher.ExecuteScalarAsync<int>(
        "SELECT count(*)::int FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");

    private async Task InsertAsAnOlderInstanceAsync(DateTimeOffset occurrence)
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO backup_run (id, trigger, state, scheduled_for, started_at, host, destination_id)
            VALUES (@id, 'scheduled', 'running', @occurrence, @occurrence, 'older', 'destination')
            """,
            new { id = Guid.CreateVersion7(), occurrence });
    }
}
