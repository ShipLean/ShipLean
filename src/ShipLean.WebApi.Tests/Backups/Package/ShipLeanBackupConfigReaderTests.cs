using Dapper;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Backups.Config;
using ShipLean.Application.Features.Backups.Package;
using ShipLean.Application.Features.Backups.Runs;
using ShipLean.Application.Storage;
using ShipLean.Backups;
using ShipLean.LocalEnvironment.Database;

namespace ShipLean.WebApi.Tests.Backups.Package;

// The reader over a backup_settings row written as it is stored today: the destination as camelCase jsonb, the secrets
// under the data protection purpose spelled out here, so a changed purpose fails.
[TestFixture]
public class ShipLeanBackupConfigReaderTests
{
    private const string App = "Host=db.example;Port=5432;Database=shiplean";
    private const string Elsewhere = "Host=db.example;Port=5432;Database=blobs";

    private readonly EphemeralDataProtectionProvider _protection = new();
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
    public async Task ConfigReader_WhenAttachmentsAreInTheDatabase_ShouldNotIncludeFiles()
    {
        await SaveAsync(includeAttachments: true);

        var config = await Reader(BlobStoreKind.Postgres, App).ReadAsync(CancellationToken.None);

        config.ShouldNotBeNull().IncludeFiles.ShouldBeFalse();
    }

    [TestCase(BlobStoreKind.Postgres, true)]
    [TestCase(BlobStoreKind.S3, true)]
    [TestCase(BlobStoreKind.File, true)]
    [TestCase(BlobStoreKind.File, false)]
    public async Task ConfigReader_WhenAttachmentsAreElsewhere_ShouldIncludeFilesAsSwitched(BlobStoreKind kind, bool switchedOn)
    {
        await SaveAsync(switchedOn);

        var config = await Reader(kind, Elsewhere).ReadAsync(CancellationToken.None);

        config.ShouldNotBeNull().IncludeFiles.ShouldBe(switchedOn);
    }

    [Test]
    public async Task ConfigReader_WhenOldSecretsSaved_ShouldReadThem()
    {
        await SaveAsync(includeAttachments: false);

        var config = await Reader(BlobStoreKind.File, Elsewhere).ReadAsync(CancellationToken.None);

        config.ShouldBe(new BackupConfig(
            true,
            new BackupDestinationConfig("s3", new S3DestinationConfig("eu-west-1", "http://s3.example:9000", "bucket", "nightly/", true, "key-id", "the secret key")),
            "30 3 * * *", 7, false, "the passphrase", 4, new DateTimeOffset(2026, 10, 24, 9, 0, 0, TimeSpan.Zero)));
    }

    // No keys saved: the server's default AWS credentials are used.
    [Test]
    public async Task ConfigReader_WhenNoSecretKeyIsSaved_ShouldReadNone()
    {
        await SaveAsync(includeAttachments: false);
        await using var connection = await _dataSource.OpenConnectionAsync();
        await connection.ExecuteAsync("UPDATE backup_settings SET destination_secret = NULL, destination = destination - 'accessKeyId'");

        var config = await Reader(BlobStoreKind.File, Elsewhere).ReadAsync(CancellationToken.None);

        var destination = config.ShouldNotBeNull().Destination.S3.ShouldNotBeNull();
        destination.AccessKeyId.ShouldBeNull();
        destination.SecretKey.ShouldBeNull();
    }

    [Test]
    public async Task ConfigReader_WhenNothingIsSaved_ShouldReturnNull()
    {
        var config = await Reader(BlobStoreKind.File, Elsewhere).ReadAsync(CancellationToken.None);

        config.ShouldBeNull();
    }

    [Test]
    public async Task ConfigReader_WhenTheRowHasNoPassphrase_ShouldThrow()
    {
        await SaveAsync(includeAttachments: false);
        await using var connection = await _dataSource.OpenConnectionAsync();
        await connection.ExecuteAsync("UPDATE backup_settings SET passphrase = NULL");

        var read = () => Reader(BlobStoreKind.File, Elsewhere).ReadAsync(CancellationToken.None);

        await read.ShouldThrowAsync<InvalidOperationException>();
    }

    private ShipLeanBackupConfigReader Reader(BlobStoreKind kind, string blobConnection)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DatabaseServices.ConnectionKey] = App,
                [BlobStoreServices.DbConnectionKey] = blobConnection,
            })
            .Build();
        return new ShipLeanBackupConfigReader(
            new BackupSettingsRows(_dataSource), new BackupSecrets(_protection), new BlobStoreChoice(kind, "setting", "description", null), configuration);
    }

    private async Task SaveAsync(bool includeAttachments)
    {
        var protector = _protection.CreateProtector("ShipLean.Instance.Backups.Secret.v1");
        await using var connection = await _dataSource.OpenConnectionAsync();
        await connection.ExecuteAsync(
            """
            INSERT INTO backup_settings (id, enabled, provider, destination, destination_secret, cron, keep_count, include_attachments,
                                         passphrase, passphrase_generation, updated_at)
            VALUES (1, true, 's3',
                    '{"region":"eu-west-1","endpointUrl":"http://s3.example:9000","bucket":"bucket","prefix":"nightly/","forcePathStyle":true,"accessKeyId":"key-id"}',
                    @secretKey, '30 3 * * *', 7, @includeAttachments, @passphrase, 4, '2026-10-24T09:00:00Z')
            """,
            new { secretKey = protector.Protect("the secret key"), passphrase = protector.Protect("the passphrase"), includeAttachments });
    }
}
