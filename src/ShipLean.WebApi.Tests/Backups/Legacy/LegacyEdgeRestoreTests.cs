using System.Text;
using System.Text.Json;
using Dapper;
using ShipLean.Application.Storage;
using ShipLean.LocalEnvironment.Database;
using ShipLean.WebApi.Tests.Backups.EndToEnd;
using static ShipLean.WebApi.Tests.Backups.Legacy.LegacyBackupRestoreTests;

namespace ShipLean.WebApi.Tests.Backups.Legacy;

// The cases LegacyBackupRestoreTests' recording lacks (EdgeFiles/, made by LegacyEdgeBackupRecorder): a passphrase that
// isn't ASCII, content types the envelope's JSON escapes, avatar and link preview keys, a 1 MiB file, and an object
// whose plaintext is exactly one cipher record. An S3 destination without an endpoint needs real AWS and is not here.
// As there, the files are never hand-edited.
[TestFixture]
public class LegacyEdgeRestoreTests
{
    private const int OneRecord = 1024 * 1024;

    // Header, one full record and the empty final one, each record with its 5-byte header and 16-byte tag.
    private const int OneRecordObjectLength = 36 + (5 + OneRecord + 16) + (5 + 16);

    private ClonedDatabase _server = null!;
    private EdgeExpected _expected = null!;
    private string _scratch = null!;

    internal static string FilesFolder => Path.Combine(Path.GetDirectoryName(LegacyBackupRestoreTests.FilesFolder)!, "EdgeFiles");

    internal static string BucketFolder => Path.Combine(FilesFolder, "bucket");

    [OneTimeSetUp]
    public async Task PrepareAsync()
    {
        await using (var file = File.OpenRead(Path.Combine(FilesFolder, "expected.json")))
        {
            _expected = (await JsonSerializer.DeserializeAsync<EdgeExpected>(file, JsonSerializerOptions.Web))!;
        }
        _scratch = Directory.CreateTempSubdirectory("shiplean-legacy-edge-").FullName;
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

    [Test]
    public async Task LegacyEdgeBackup_WhenDecryptedAndRestored_ShouldHoldTheRecordedRows()
    {
        var dump = Path.Combine(_scratch, "edge.dump");

        var decrypt = await RestoreRunbook.DecryptAsync(ObjectPath(_expected.Database.Object), dump, _expected.Passphrase);
        decrypt.ExitCode.ShouldBe(0, decrypt.Error);
        Hash(await File.ReadAllBytesAsync(dump)).ShouldBe(_expected.Database.Sha256);

        await using var database = await RestoreRunbook.CreateEmptyDatabaseAsync(_server.ConnectionString);
        var restore = await database.PgRestoreAsync(dump);
        restore.ExitCode.ShouldBe(0, restore.Error);

        await using var connection = await database.OpenAsync();
        _expected.Rows.Values.ShouldAllBe(count => count > 0);
        (await RowCountsAsync(connection)).ShouldBe(_expected.Rows, ignoreOrder: true);
        (await connection.QueryAsync<string>(AttachmentNamesSql)).ShouldBe(_expected.AttachmentNames);
    }

    [Test]
    public async Task LegacyEdgeAttachments_WhenRestored_ShouldMatchKeysTypesAndHashes()
    {
        var objects = Path.Combine(BucketFolder, _expected.Prefix, "attachments", "g1");
        var plain = Path.Combine(_scratch, "envelopes");
        var blobs = Path.Combine(_scratch, "blobs");

        var decrypt = await RestoreRunbook.DecryptAsync(objects, plain, _expected.Passphrase);
        decrypt.ExitCode.ShouldBe(0, decrypt.Error);
        var restore = await RestoreRunbook.RestoreBlobsAsync(objects, blobs, _expected.Passphrase);
        restore.ExitCode.ShouldBe(0, restore.Error);

        _expected.Attachments.Count.ShouldBe(8);
        Directory.EnumerateFiles(blobs, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(blobs, path).Replace('\\', '/'))
            .ShouldBe(_expected.Attachments.Select(a => a.Key), ignoreOrder: true);
        var store = new LocalDiskBlobStore(blobs);
        foreach (var attachment in _expected.Attachments)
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

        // The object that ends in an empty record is really in the recording.
        var full = _expected.Attachments.Single(a => a.Object == _expected.OneRecordObject);
        new FileInfo(ObjectPath(full.Object)).Length.ShouldBe(OneRecordObjectLength);
        var fullPlain = Path.Combine(plain, Path.GetRelativePath(objects, ObjectPath(full.Object)));
        new FileInfo(fullPlain[..^".slbk".Length]).Length.ShouldBe(OneRecord);
    }

    [TestCase(NormalizationForm.FormC)]
    [TestCase(NormalizationForm.FormD)]
    public async Task LegacyEdgePassphrase_WhenNormalised_ShouldBeRefused(NormalizationForm form)
    {
        var normalised = _expected.Passphrase.Normalize(form);
        var dump = Path.Combine(_scratch, $"normalised-{form}.dump");
        string.Equals(normalised, _expected.Passphrase, StringComparison.Ordinal).ShouldBeFalse(_expected.PassphraseForm);

        var refused = await RestoreRunbook.DecryptAsync(ObjectPath(_expected.Database.Object), dump, normalised);

        refused.ExitCode.ShouldBe(1, refused.Error);
        File.Exists(dump).ShouldBeFalse();
        var accepted = await RestoreRunbook.DecryptAsync(ObjectPath(_expected.Database.Object), dump, _expected.Passphrase);
        accepted.ExitCode.ShouldBe(0, accepted.Error);
    }

    private static string ObjectPath(string objectName) => Path.Combine(BucketFolder, objectName);

    // EdgeFiles/expected.json: what LegacyEdgeBackupRecorder saw. OneRecordObject names the object whose plaintext is
    // exactly 1 MiB.
    public sealed record EdgeExpected(
        string Passphrase,
        string PassphraseForm,
        string Prefix,
        string OneRecordObject,
        ObjectRecord Database,
        IReadOnlyDictionary<string, long> Rows,
        IReadOnlyList<string> AttachmentNames,
        IReadOnlyList<AttachmentRecord> Attachments);
}
