using System.Text;
using Microsoft.Extensions.Configuration;
using ShipLean.Application.Database;
using ShipLean.Application.Features.Backups;
using ShipLean.Application.Features.Backups.Cli;
using ShipLean.Application.Storage;
using ShipLean.Backups;
using ShipLean.Backups.Crypto;
using ShipLean.Contracts.Blobs;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport.Storage;

namespace ShipLean.WebApi.Tests.Backups.Cli;

// SHIP-793: what is ShipLean's own about the decrypt-backup and restore-blobs verbs, run through BackupCommands.RunAsync:
// its setting names, its blob stores and the usage text. The verbs themselves are tested in the backup package.
[TestFixture]
public class BackupCommandsTests
{
    private const string Passphrase = "correct horse battery staple";

    private string _dir = null!;
    private string _blobRoot = null!;

    [SetUp]
    public void CreateFolders()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"shiplean-cli-test-{Guid.NewGuid():N}");
        _blobRoot = Path.Combine(_dir, "blobs");
        Directory.CreateDirectory(_dir);
    }

    [TearDown]
    public void DeleteFolders() => Directory.Delete(_dir, recursive: true);

    [Test]
    public async Task RestoreBlobs_WhenDiskStore_ShouldPutKeysWithContentType()
    {
        await EncryptedBlobAsync("in/g1/a.slbk", "attachments/one", "image/png", "pixels");

        var run = await RunAsync(["restore-blobs", "--in", Path.Combine(_dir, "in")]);

        run.Exit.ShouldBe(0);
        await AssertBlobAsync(new LocalDiskBlobStore(_blobRoot), "attachments/one", "image/png", "pixels");
    }

    [Test]
    public async Task RestoreBlobs_WhenPostgresStore_ShouldResolveAndPut()
    {
        await using var database = await FreshDatabase.CreateAsync(includeSeed: false);
        PostgresBlobStore.ApplySchema(DatabaseServices.PinUtc(database.ConnectionString));
        await EncryptedBlobAsync("in/a.slbk", "attachments/pg", "image/gif", "gifbytes");

        var run = await RunAsync(
            ["restore-blobs", "--in", Path.Combine(_dir, "in")],
            (BlobStoreServices.DbConnectionKey, database.ConnectionString));

        run.Exit.ShouldBe(0, run.Error);
        await using var store = new PostgresBlobStore(DatabaseServices.PinUtc(database.ConnectionString));
        await AssertBlobAsync(store, "attachments/pg", "image/gif", "gifbytes");
    }

    [Test]
    public async Task RestoreBlobs_WhenS3Store_ShouldResolveAndPut()
    {
        var connection = await S3Server.NewBucketAsync();
        await EncryptedBlobAsync("in/a.slbk", "attachments/s3", "image/gif", "gifbytes");

        // S3 wins over Postgres, so the other setting is not read, however it is written.
        var run = await RunAsync(
            ["restore-blobs", "--in", Path.Combine(_dir, "in")],
            (BlobStoreServices.S3ConnectionKey, S3Server.ToSetting(connection)),
            (BlobStoreServices.DbConnectionKey, "nonsense"));

        run.Exit.ShouldBe(0, run.Error);
        using var store = new S3BlobStore(connection);
        await AssertBlobAsync(store, "attachments/s3", "image/gif", "gifbytes");
    }

    // A password with ';' and '=' that isn't quoted: its tail is read as a setting of its own.
    [TestCase("Host=db;Password=Zebra;Quokka=Walrus")]
    [TestCase("Host=db;Password=Zebra;Quokka")]
    [TestCase("Host=db;Password=Zebra;Port=Quokka")]
    public async Task RestoreBlobs_WhenDbConnectionMalformed_ShouldNameTheSettingAndNotItsValue(string value)
    {
        await EncryptedBlobAsync("in/a.slbk", "attachments/one", "text/plain", "x");

        var run = await RunAsync(["restore-blobs", "--in", Path.Combine(_dir, "in")], (BlobStoreServices.DbConnectionKey, value));

        run.Exit.ShouldBe(1);
        run.Error.ShouldContain("SHIPLEAN_BLOB_DB_CONNECTION is not a valid connection string.");
        var said = run.Output + run.Error;
        said.ShouldNotContain("Zebra");
        said.ShouldNotContain("Quokka");
        said.ShouldNotContain("Walrus");
        said.ShouldNotContain("port", Case.Insensitive);
    }

    [Test]
    public async Task RestoreBlobs_WhenStoreMisconfigured_ShouldExitOne()
    {
        await EncryptedBlobAsync("in/a.slbk", "attachments/one", "text/plain", "x");

        var run = await RunAsync(
            ["restore-blobs", "--in", Path.Combine(_dir, "in")],
            (BlobStoreServices.S3ConnectionKey, "nonsense=1"));

        run.Exit.ShouldBe(1);
        run.Error.ShouldContain("blob store from SHIPLEAN_BLOB_* could not be opened");
    }

    [Test]
    public async Task Usage_WhenPrinted_ShouldNameShipLeansSettings()
    {
        var run = await RunAsync(["restore-blobs"]);

        run.Exit.ShouldBe(2);
        run.Error.ShouldContain("restore-blobs --in <folder of attachments .slbk objects");
        run.Error.ShouldContain("The passphrase is read from SHIPLEAN_BACKUP_PASSPHRASE,");
        run.Error.ShouldContain("the blob store that SHIPLEAN_BLOB_* select.");
    }

    [Test]
    public async Task RestoreBlobs_WhenTempFolderSet_ShouldDecryptIntoIt()
    {
        await EncryptedBlobAsync("in/a.slbk", "attachments/one", "text/plain", "x");
        var missing = Path.Combine(_dir, "no-such-temp");

        var run = await RunAsync(["restore-blobs", "--in", Path.Combine(_dir, "in")], ("SHIPLEAN_BACKUP_TEMP", missing));

        run.Exit.ShouldBe(1);
        run.Error.ShouldContain(Path.Combine(missing, "shiplean-backup-"));
        run.Error.ShouldContain("SHIPLEAN_BACKUP_TEMP");
    }

    [Test]
    public void Handles_WhenUnknownVerb_ShouldBeFalse()
    {
        BackupCommands.Handles("serve").ShouldBeFalse();
        BackupCommands.Handles("decrypt-backup").ShouldBeTrue();
        BackupCommands.Handles("restore-blobs").ShouldBeTrue();
    }

    private async Task<CliRun> RunAsync(string[] args, params (string Key, string Value)[] extra)
    {
        var settings = new Dictionary<string, string?>
        {
            [BlobStoreServices.RootKey] = _blobRoot,
            ["SHIPLEAN_BACKUP_TEMP"] = _dir,
            ["SHIPLEAN_BACKUP_PASSPHRASE"] = Passphrase,
        };
        foreach (var pair in extra)
        {
            settings[pair.Key] = pair.Value;
        }

        var output = new StringWriter();
        var error = new StringWriter();
        var exit = await BackupCommands.RunAsync(args, TextReader.Null, output, error, new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return new CliRun(exit, output.ToString(), error.ToString());
    }

    // An attachment's object as a backup stores it: the package's envelope, encrypted.
    private async Task EncryptedBlobAsync(string relativePath, string key, string contentType, string content)
    {
        using var envelope = new MemoryStream();
        await BackupFileEnvelope.WriteAsync(
            envelope, new BackupFile(key), contentType, new MemoryStream(Encoding.UTF8.GetBytes(content)), CancellationToken.None);

        var path = Path.Combine(_dir, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = File.Create(path);
        await using var encryptor = new AesGcmBackupCipher(ShipLeanBackups.Options).OpenEncryptor(file, Passphrase);
        await encryptor.WriteAsync(envelope.ToArray());
    }

    private static async Task AssertBlobAsync(IBlobStore store, string key, string contentType, string content)
    {
        var blob = await store.GetAsync(key, CancellationToken.None);
        blob.ShouldNotBeNull();
        blob.ContentType.ShouldBe(contentType);
        using var reader = new StreamReader(blob.Content);
        (await reader.ReadToEndAsync()).ShouldBe(content);
    }

    private sealed record CliRun(int Exit, string Output, string Error);
}
