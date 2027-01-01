using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Backups.Runs;
using ShipLean.LocalEnvironment.Database;

namespace ShipLean.WebApi.Tests.Backups.Config;

// The one backup_settings row on Postgres, and its optimistic write. Each test gets an empty database of its own.
[TestFixture]
public class BackupSettingsRowsTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 24, 14, 0, 0, TimeSpan.Zero);

    private ClonedDatabase _database = null!;
    private NpgsqlDataSource _dataSource = null!;

    [SetUp]
    public async Task CloneDatabase()
    {
        _database = await ShipLeanDatabase.CloneEmptyAsync();
        _dataSource = NpgsqlDataSource.Create(DatabaseServices.PinUtc(_database.ConnectionString));
    }

    [TearDown]
    public async Task DropDatabase()
    {
        await _dataSource.DisposeAsync();
        await _database.DisposeAsync();
    }

    [Test]
    public async Task SettingsRows_WhenWritten_ShouldReadBack()
    {
        var rows = new BackupSettingsRows(_dataSource);
        (await rows.ReadAsync()).ShouldBeNull();
        var first = Settings(Start, generation: 1);

        (await rows.TryWriteAsync(first, null)).ShouldBeTrue();

        (await rows.ReadAsync()).ShouldBe(first);
        var second = first with { Enabled = false, Cron = "30 3 * * *", KeepCount = 30, PassphraseGeneration = 2, UpdatedAt = Start.AddMinutes(5) };
        (await rows.TryWriteAsync(second, first.UpdatedAt)).ShouldBeTrue();
        (await rows.ReadAsync()).ShouldBe(second);
    }

    [Test]
    public async Task SettingsRows_WhenStaleWrite_ShouldReturnFalse()
    {
        var rows = new BackupSettingsRows(_dataSource);
        var first = Settings(Start, generation: 1);
        (await rows.TryWriteAsync(first, null)).ShouldBeTrue();
        var winner = first with { PassphraseGeneration = 2, UpdatedAt = Start.AddMinutes(1) };
        (await rows.TryWriteAsync(winner, first.UpdatedAt)).ShouldBeTrue();

        var stale = first with { PassphraseGeneration = 2, Passphrase = "protected-other", UpdatedAt = Start.AddMinutes(2) };
        (await rows.TryWriteAsync(stale, first.UpdatedAt)).ShouldBeFalse();
        (await rows.TryWriteAsync(stale, null)).ShouldBeFalse();
        (await rows.TryWriteAsync(stale with { UpdatedAt = winner.UpdatedAt }, winner.UpdatedAt)).ShouldBeFalse();

        (await rows.ReadAsync()).ShouldBe(winner);
    }

    private static BackupSettingsRow Settings(DateTimeOffset updatedAt, int generation) => new(
        Enabled: true,
        Provider: "s3",
        Destination: """{"bucket": "shiplean-backups", "region": "eu-west-1"}""",
        DestinationSecret: "protected-secret",
        SecretLast4: "WXYZ",
        Cron: "0 2 * * *",
        KeepCount: 14,
        IncludeAttachments: true,
        Passphrase: "protected-passphrase",
        PassphraseGeneration: generation,
        PassphraseSetAt: updatedAt,
        UpdatedAt: updatedAt,
        UpdatedBy: null);
}
