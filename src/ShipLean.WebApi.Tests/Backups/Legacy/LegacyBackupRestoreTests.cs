using System.Security.Cryptography;
using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Application.Storage;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.WebApi.Tests.Backups.EndToEnd;

namespace ShipLean.WebApi.Tests.Backups.Legacy;

// Backups that ShipLean wrote before the engine moved to the ShipLean.Backups package (Files/, made by
// LegacyBackupRecorder) still restore. These files prove it for every instance's existing bucket, so they are never
// hand-edited, and this test drives only what outlives the move: decrypt-backup and restore-blobs through
// BackupCommands.RunAsync (RestoreRunbook), pg_restore, and the blob store.
[TestFixture]
public class LegacyBackupRestoreTests
{
    // Every row count and name the recording holds, read the same way on the live and the restored database.
    public const string RowCountsSql = """
        SELECT 'work_item' AS "Table", count(*) AS "Count" FROM work_item
        UNION ALL SELECT 'attachment', count(*) FROM attachment
        UNION ALL SELECT 'app_user', count(*) FROM app_user
        UNION ALL SELECT 'project', count(*) FROM project
        UNION ALL SELECT 'backup_settings', count(*) FROM backup_settings
        """;

    public const string AttachmentNamesSql = "SELECT name FROM attachment ORDER BY name COLLATE \"C\"";

    private ClonedDatabase _server = null!;
    private Expected _expected = null!;
    private string _scratch = null!;

    public static string FilesFolder => Path.Combine(RepoPaths.Root, "src", "ShipLean.WebApi.Tests", "Backups", "Legacy", "Files");

    public static string BucketFolder => Path.Combine(FilesFolder, "bucket");

    public static async Task<Expected> ReadExpectedAsync()
    {
        await using var file = File.OpenRead(Path.Combine(FilesFolder, "expected.json"));
        return (await JsonSerializer.DeserializeAsync<Expected>(file, JsonSerializerOptions.Web))!;
    }

    public static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    public static async Task<IReadOnlyDictionary<string, long>> RowCountsAsync(NpgsqlConnection connection)
        => (await connection.QueryAsync<(string Table, long Count)>(RowCountsSql)).ToDictionary(r => r.Table, r => r.Count);

    [OneTimeSetUp]
    public async Task PrepareAsync()
    {
        _expected = await ReadExpectedAsync();
        _scratch = Directory.CreateTempSubdirectory("shiplean-legacy-").FullName;
        // Only for its server: each restore goes into a new, empty database next to it.
        _server = await ShipLeanDatabase.CloneEmptyAsync();
    }

    [OneTimeTearDown]
    public async Task CleanUpAsync()
    {
        if (_server is not null)
        {
            await _server.DisposeAsync();
        }
        if (_scratch is not null)
        {
            Directory.Delete(_scratch, recursive: true);
        }
    }

    [TestCase(1)]
    [TestCase(2)]
    public async Task LegacyBackup_WhenDecryptedAndRestored_ShouldHoldTheRecordedRows(int generation)
    {
        var recorded = _expected.For(generation);
        var dump = Path.Combine(_scratch, $"g{generation}.dump");

        var decrypt = await RestoreRunbook.DecryptAsync(ObjectPath(recorded.Database.Object), dump, recorded.Passphrase);
        decrypt.ExitCode.ShouldBe(0, decrypt.Error);
        Hash(await File.ReadAllBytesAsync(dump)).ShouldBe(recorded.Database.Sha256);

        await using var database = await RestoreRunbook.CreateEmptyDatabaseAsync(_server.ConnectionString);
        var restore = await database.PgRestoreAsync(dump);
        restore.ExitCode.ShouldBe(0, restore.Error);

        await using var connection = await database.OpenAsync();
        recorded.Rows.Values.ShouldAllBe(count => count > 0);
        (await RowCountsAsync(connection)).ShouldBe(recorded.Rows, ignoreOrder: true);
        (await connection.QueryAsync<string>(AttachmentNamesSql)).ShouldBe(recorded.AttachmentNames);
    }

    [TestCase(1)]
    [TestCase(2)]
    public async Task LegacyAttachments_WhenRestored_ShouldMatchKeysTypesAndHashes(int generation)
    {
        var recorded = _expected.For(generation);
        recorded.Attachments.Count.ShouldBe(3);
        var objects = Path.Combine(BucketFolder, _expected.Destination.Prefix, "attachments", $"g{generation}");
        var plain = Path.Combine(_scratch, $"envelopes-g{generation}");
        var blobs = Path.Combine(_scratch, $"blobs-g{generation}");

        var decrypt = await RestoreRunbook.DecryptAsync(objects, plain, recorded.Passphrase);
        decrypt.ExitCode.ShouldBe(0, decrypt.Error);
        var restore = await RestoreRunbook.RestoreBlobsAsync(objects, blobs, recorded.Passphrase);
        restore.ExitCode.ShouldBe(0, restore.Error);

        Directory.EnumerateFiles(blobs, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(blobs, path).Replace('\\', '/'))
            .ShouldBe(recorded.Attachments.Select(a => a.Key), ignoreOrder: true);
        var store = new LocalDiskBlobStore(blobs);
        foreach (var attachment in recorded.Attachments)
        {
            var envelope = Path.Combine(plain, Path.GetRelativePath(objects, ObjectPath(attachment.Object)));
            Hash(await File.ReadAllBytesAsync(envelope[..^".slbk".Length])).ShouldBe(attachment.Sha256, attachment.Object);

            var blob = await store.GetAsync(attachment.Key, CancellationToken.None);
            blob.ShouldNotBeNull(attachment.Key);
            blob.ContentType.ShouldBe(attachment.ContentType, attachment.Key);
            using var bytes = new MemoryStream();
            await using (blob.Content)
            {
                await blob.Content.CopyToAsync(bytes);
            }
            Hash(bytes.ToArray()).ShouldBe(attachment.ContentSha256, attachment.Key);
        }
    }

    [Test]
    public async Task LegacyBackup_WhenOldPassphraseUsedOnNewGeneration_ShouldRefuse()
    {
        var older = _expected.For(1);
        var newer = _expected.For(2);
        var dump = Path.Combine(_scratch, "refused.dump");

        var refused = await RestoreRunbook.DecryptAsync(ObjectPath(newer.Database.Object), dump, older.Passphrase);

        refused.ExitCode.ShouldBe(1, refused.Error);
        File.Exists(dump).ShouldBeFalse();
        // The same call with the right passphrase writes the file, so the refusal was about the passphrase.
        var accepted = await RestoreRunbook.DecryptAsync(ObjectPath(newer.Database.Object), dump, newer.Passphrase);
        accepted.ExitCode.ShouldBe(0, accepted.Error);
        File.Exists(dump).ShouldBeTrue();
    }

    private static string ObjectPath(string objectName) => Path.Combine(BucketFolder, objectName);

    // Files/expected.json: what LegacyBackupRecorder saw while it made the files.
    public sealed record Expected(
        DestinationRecord Destination, IReadOnlyList<GenerationRecord> Generations, IReadOnlyList<SecretRecord> Secrets)
    {
        public GenerationRecord For(int generation) => Generations.Single(g => g.Generation == generation);
    }

    // The destination id, with the settings it was made from.
    public sealed record DestinationRecord(
        string Id, string Provider, string Region, string? EndpointUrl, string Bucket, string Prefix, bool ForcePathStyle);

    public sealed record GenerationRecord(
        int Generation,
        string Passphrase,
        ObjectRecord Database,
        IReadOnlyDictionary<string, long> Rows,
        IReadOnlyList<string> AttachmentNames,
        IReadOnlyList<AttachmentRecord> Attachments);

    // Sha256 is of the object's decrypted bytes.
    public sealed record ObjectRecord(string Object, string Sha256);

    // Sha256 is of the decrypted object (the envelope), ContentSha256 of the attachment inside it.
    public sealed record AttachmentRecord(string Object, string Sha256, string Key, string ContentType, string ContentSha256);

    // A value as an instance's database holds it, and what it must still open to.
    public sealed record SecretRecord(string Name, string Protected, string Plain);
}
