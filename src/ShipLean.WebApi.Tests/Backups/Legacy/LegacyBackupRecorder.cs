using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Backups.Engine;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Backups.Dtos;
using ShipLean.TestSupport;
using ShipLean.WebApi.Tests.Backups.EndToEnd;
using ShipLean.WebApi.Tests.WorkItemDetails.Attachments;
using static ShipLean.WebApi.Tests.Backups.Legacy.LegacyBackupRestoreTests;

namespace ShipLean.WebApi.Tests.Backups.Legacy;

// Writes Files/, the backups that LegacyBackupRestoreTests and LegacySecretsTests read. It is run by hand, once, on the
// code from before the engine moved; recording again on newer code would throw the proof away. Seed data and test
// passphrases only.
//
// A run records the machine's host name in backup_run, which is inside the dump, so record under a made-up one:
//   unshare --map-root-user --uts sh -c 'hostname recorder && dotnet test src/ShipLean.WebApi.Tests -c Release
//     --filter "FullyQualifiedName~LegacyBackupRecorder"'
[TestFixture]
[Explicit("Overwrites the recorded legacy backups.")]
public class LegacyBackupRecorder : BackupRoundTripFixture
{
    private const string RecordingHost = "recorder";
    private const string FirstPassphrase = "legacy test passphrase, generation one";
    private const string SecondPassphrase = "legacy test passphrase, generation two";
    private const int OverOneRecord = 1024 * 1024 + 4097;

    [Test]
    public async Task Record_WhenRunByHand_ShouldWriteTheLegacyFiles()
    {
        Dns.GetHostName().ShouldBe(RecordingHost, "the host name goes into the dump: see the comment on this class");
        var uploaded = await UploadAsync();
        await SaveAsync(FirstPassphrase);
        var first = await RecordRunAsync();

        await CreateItemAsync("Added between the two recorded backups");
        await SaveAsync(SecondPassphrase);
        var second = await RecordRunAsync();

        if (Directory.Exists(FilesFolder))
        {
            Directory.Delete(FilesFolder, recursive: true);
        }
        foreach (var item in await ListAsync(string.Empty))
        {
            await DownloadAsync(item.Key, Path.Combine(BucketFolder, Path.GetDirectoryName(item.Key)!));
        }

        var expected = new Expected(
            await DestinationAsync(),
            [await DescribeAsync(first, FirstPassphrase, uploaded), await DescribeAsync(second, SecondPassphrase, uploaded)],
            await SecretsAsync());
        await File.WriteAllTextAsync(
            Path.Combine(FilesFolder, "expected.json"),
            JsonSerializer.Serialize(expected, new JsonSerializerOptions(JsonSerializerOptions.Web) { WriteIndented = true }) + "\n");
        await WriteKeyRingAsync();

        (await ListAsync(string.Empty)).Count.ShouldBe(8);
        first.Run.PassphraseGeneration.ShouldBe(1);
        second.Run.PassphraseGeneration.ShouldBe(2);
    }

    // Empty, a non-ASCII name, and just over one 1 MiB cipher record. Returns the hash of each.
    private async Task<IReadOnlyList<string>> UploadAsync()
    {
        var url = $"api/work-items/{SeedIds.WorkItems.Ship90}/attachments";
        var large = new byte[OverOneRecord];
        new Random(3222).NextBytes(large);
        (string Name, string Type, byte[] Bytes)[] files =
        [
            ("empty.bin", "application/octet-stream", []),
            ("résumé-บันทึก-备份.txt", "text/plain; charset=utf-8", "Sample notes: é บันทึก 备份\n"u8.ToArray()),
            ("large.bin", "application/octet-stream", large),
        ];
        var hashes = new List<string>();
        foreach (var (name, type, bytes) in files)
        {
            AttachmentDto added = await AttachmentUploads.UploadAsync(Client, url, name, type, bytes);
            added.Name.ShouldBe(name);
            hashes.Add(Hash(bytes));
        }
        return hashes;
    }

    private async Task<Recorded> RecordRunAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var rows = await RowCountsAsync(connection);
        IReadOnlyList<string> names = [.. await connection.QueryAsync<string>(AttachmentNamesSql)];
        var run = await RunNowAsync();
        run.State.ShouldBe(BackupRunState.Succeeded, run.Error);
        run.AttachmentsCopied.ShouldBe(3);
        return new Recorded(run, rows, names);
    }

    private async Task<DestinationRecord> DestinationAsync()
    {
        var config = (await Host.Services.GetRequiredService<IBackupConfigReader>().ReadAsync(CancellationToken.None))!;
        await using var connection = await OpenDatabaseAsync();
        (await connection.QueryAsync<string>("SELECT DISTINCT destination_id FROM backup_run WHERE destination_id IS NOT NULL"))
            .ShouldBe([config.DestinationId]);
        var s3 = config.Destination.S3!;
        return new DestinationRecord(
            config.DestinationId, "s3", s3.Region, s3.EndpointUrl, s3.Bucket, s3.Prefix, s3.ForcePathStyle);
    }

    private async Task<GenerationRecord> DescribeAsync(Recorded recorded, string passphrase, IReadOnlyList<string> uploaded)
    {
        var generation = recorded.Run.PassphraseGeneration;
        var databaseKey = recorded.Run.DatabaseObjectKey!;
        var database = new ObjectRecord(databaseKey, Hash(await PlainAsync(databaseKey, passphrase)));
        var attachments = new List<AttachmentRecord>();
        foreach (var item in await ListAsync($"{BackupPrefix}attachments/g{generation}/"))
        {
            var plain = await PlainAsync(item.Key, passphrase);
            using var envelope = new MemoryStream(plain);
            var (key, contentType, content) = await BlobEnvelope.ReadAsync(envelope);
            using var bytes = new MemoryStream();
            await content.CopyToAsync(bytes);
            attachments.Add(new AttachmentRecord(item.Key, Hash(plain), key, contentType, Hash(bytes.ToArray())));
        }
        attachments.Select(a => a.ContentSha256).ShouldBe(uploaded, ignoreOrder: true);
        return new GenerationRecord(generation, passphrase, database, recorded.Rows, recorded.AttachmentNames, attachments);
    }

    private async Task<byte[]> PlainAsync(string objectName, string passphrase)
    {
        var output = Path.Combine(Scratch, Guid.NewGuid().ToString("N"));
        var decrypt = await RestoreRunbook.DecryptAsync(Path.Combine(BucketFolder, objectName), output, passphrase);
        decrypt.ExitCode.ShouldBe(0, decrypt.Error);
        return await File.ReadAllBytesAsync(output);
    }

    private async Task<IReadOnlyList<SecretRecord>> SecretsAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var row = await connection.QuerySingleAsync<(string S3, string Passphrase)>(
            "SELECT destination_secret, passphrase FROM backup_settings");
        var s3 = (await Host.Services.GetRequiredService<IBackupConfigReader>().ReadAsync(CancellationToken.None))!.Destination.S3!;
        return [new SecretRecord("s3SecretKey", row.S3, s3.SecretKey!), new SecretRecord("passphrase", row.Passphrase, SecondPassphrase)];
    }

    private async Task WriteKeyRingAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var keys = await connection.QueryAsync<string>("SELECT xml FROM data_protection_key ORDER BY id");
        await File.WriteAllTextAsync(
            Path.Combine(FilesFolder, "keyring.xml"), new XElement("keyRing", keys.Select(XElement.Parse)) + "\n");
    }

    private sealed record Recorded(BackupRunDto Run, IReadOnlyDictionary<string, long> Rows, IReadOnlyList<string> AttachmentNames);
}
