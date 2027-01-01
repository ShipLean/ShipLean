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
}
