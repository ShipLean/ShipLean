using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Diagnostics;
using Dapper;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Backups.EndToEnd;
using ShipLean.WebApi.Tests.Profile;
using ShipLean.WebApi.Tests.WorkItemDetails.Attachments;
using ShipLean.Application.Storage;
using static ShipLean.WebApi.Tests.Backups.Legacy.LegacyBackupRestoreTests;
using static ShipLean.WebApi.Tests.Backups.Legacy.LegacyEdgeRestoreTests;

namespace ShipLean.WebApi.Tests.Backups.Legacy;

// Writes EdgeFiles/, the backup that LegacyEdgeRestoreTests reads. Run it by hand, once, on the code from before the
// engine moved, under a made-up host name as LegacyBackupRecorder describes. The database starts empty: one admin, one
// project and one item, made through the app's routes, and invented data only.
[TestFixture]
[Explicit("Overwrites the recorded legacy backup.")]
public class LegacyEdgeBackupRecorder : BackupRoundTripFixture
{
    private const string AdminEmail = "sample.admin@example.test";
    private const string AdminPassword = "sample-admin-password-1";

    // é composed (U+00E9) and decomposed (e, U+0301), then ß, Chinese, Thai and a character outside the BMP.
    private const string Passphrase = "edge caf\u00e9 cafe\u0301 \u00df \u5bc6\u7801 \u0e1a\u0e31\u0e19 \U0001F511";

    private const string PassphraseForm =
        "Holds \u00e9 twice: composed (U+00E9, as in NFC) and decomposed (e followed by U+0301, as in NFD). NFC and NFD both change it.";

    private const int OneMebibyte = 1024 * 1024;

    // The envelope's magic and JSON line for an application/octet-stream attachment.
    private const int EnvelopeHeader = 104;

    protected override bool UseTestSignIn => false;

    protected override IReadOnlyDictionary<string, string?> HostSettings => new Dictionary<string, string?>(base.HostSettings)
    {
        ["SHIPLEAN_ADMIN_EMAIL"] = AdminEmail,
        ["SHIPLEAN_ADMIN_PASSWORD"] = AdminPassword,
    };

    protected override Task<ClonedDatabase> CloneDatabaseAsync() => ShipLeanDatabase.CloneEmptyAsync();

    [Test]
    public async Task Record_WhenRunByHand_ShouldWriteTheEdgeFiles()
    {
        Dns.GetHostName().ShouldBe("recorder", "the host name goes into the dump: see LegacyBackupRecorder");
        await SendAsync(HttpMethod.Post, "api/auth/login", new JsonObject { ["email"] = AdminEmail, ["password"] = AdminPassword });
        var itemId = await CreateSampleItemAsync();
        await UploadAsync(itemId);
        await UploadPhotoAsync();
        await AddLinkAsync(itemId);
        await SaveAsync(Passphrase);
        await using var connection = await OpenDatabaseAsync();
        var rows = await RowCountsAsync(connection);
        IReadOnlyList<string> names = [.. await connection.QueryAsync<string>(AttachmentNamesSql)];

        var run = await RunNowAsync();

        run.Error.ShouldBeNull();
        run.AttachmentsCopied.ShouldBe(8);
        if (Directory.Exists(LegacyEdgeRestoreTests.FilesFolder))
        {
            Directory.Delete(LegacyEdgeRestoreTests.FilesFolder, recursive: true);
        }
        foreach (var item in await ListAsync(string.Empty))
        {
            await DownloadAsync(item.Key, Path.Combine(LegacyEdgeRestoreTests.BucketFolder, Path.GetDirectoryName(item.Key)!));
        }
        await WriteExpectedAsync(run.DatabaseObjectKey!, rows, names);
    }

    private async Task<JsonNode> SendAsync(HttpMethod method, string url, JsonNode body)
    {
        using var response = method == HttpMethod.Put ? await Api.PutJsonAsync(url, body) : await Api.PostJsonAsync(url, body);
        var text = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.ShouldBeTrue($"{url}: {response.StatusCode} {text}");
        return JsonNode.Parse(text)!;
    }

    private async Task<Guid> CreateSampleItemAsync()
    {
        var project = await SendAsync(HttpMethod.Post, "api/projects", new JsonObject
        {
            ["name"] = "Sample project",
            ["key"] = "SMP",
            ["memberEmails"] = new JsonArray(),
            ["workingDays"] = new JsonArray(1, 2, 3, 4, 5),
        });
        var item = await SendAsync(HttpMethod.Post, "api/work-items", new JsonObject
        {
            ["projectId"] = project["id"]!.GetValue<Guid>(),
            ["type"] = "story",
            ["title"] = "Sample story",
        });
        return item["id"]!.GetValue<Guid>();
    }

    private async Task UploadAsync(Guid itemId)
    {
        var mebibyte = new byte[OneMebibyte];
        new Random(32221).NextBytes(mebibyte);
        var fullRecord = new byte[OneMebibyte - EnvelopeHeader];
        new Random(32222).NextBytes(fullRecord);
        (string Name, string Type, byte[] Bytes)[] files =
        [
            ("drawing.svg", "image/svg+xml", "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray()),
            ("data.jsonld", "application/ld+json; charset=utf-8", "{}"u8.ToArray()),
            ("quoted.txt", "text/plain; charset=\"utf-8\"", "quoted charset\n"u8.ToArray()),
            ("odd.xml", "application/x-r&d's+xml", "<sample/>"u8.ToArray()),
            ("one-mebibyte.bin", "application/octet-stream", mebibyte),
            ("one-record.bin", "application/octet-stream", fullRecord),
        ];
        foreach (var (name, type, bytes) in files)
        {
            await AttachmentUploads.UploadAsync(Client, $"api/work-items/{itemId}/attachments", name, type, bytes);
        }
    }

    private async Task UploadPhotoAsync()
    {
        using var response = await ProfilePhotos.PutAsync(Client, TestUser.Anonymous, "image/png", ProfilePhotos.Png());
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // A page with a preview image on this machine, allowed by the admin's preview allow-list, so the app fetches and
    // stores the image itself. The list takes a host without a port, so the page is on port 80: a container publishes it.
    private async Task AddLinkAsync(Guid itemId)
    {
        const string Host = "127.0.0.1";
        const string Reply = """
            #!/bin/sh
            read -r method path version
            while read -r line; do [ "$line" = "$(printf '\r')" ] && break; done
            case "$path" in
              /page) type=text/html; file=/site/page ;;
              /card.png) type=image/png; file=/site/card ;;
              *) printf 'HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n'; exit ;;
            esac
            printf 'HTTP/1.1 200 OK\r\nContent-Type: %s\r\nContent-Length: %s\r\nConnection: close\r\n\r\n' "$type" "$(wc -c < $file)"
            cat $file

            """;
        var site = Directory.CreateDirectory(Path.Combine(Scratch, "site")).FullName;
        await File.WriteAllTextAsync(
            Path.Combine(site, "page"), "<html><head><title>Sample page</title><meta property=\"og:image\" content=\"/card.png\"></head></html>");
        await File.WriteAllBytesAsync(Path.Combine(site, "card"), ProfilePhotos.Png(128, 7));
        var script = Path.Combine(site, "reply.sh");
        await File.WriteAllTextAsync(script, Reply);
        var container = await DockerAsync(
            "run", "--detach", "--rm", "--publish", $"{Host}:80:80", "--volume", $"{site}:/site:ro", "alpine:latest",
            "nc", "-lk", "-p", "80", "-e", "sh", "/site/reply.sh");
        try
        {
            await WaitForAsync($"http://{Host}/page");
            await AddCardAsync(itemId, Host);
        }
        finally
        {
            await DockerAsync("stop", container);
        }
    }

    private async Task AddCardAsync(Guid itemId, string host)
    {
        await SendAsync(HttpMethod.Put, "api/instance/integrations", new JsonObject { ["previewAllowHosts"] = new JsonArray(host) });
        var card = await SendAsync(HttpMethod.Post, $"api/work-items/{itemId}/link-cards", new JsonObject { ["url"] = $"http://{host}/page" });

        card.ToJsonString().ShouldContain("/image");
    }

    // Docker's port proxy accepts before the script listens, so ask until the page comes back.
    private static async Task WaitForAsync(string url)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        using var http = new HttpClient();
        while (true)
        {
            try
            {
                using var response = await http.GetAsync(url, limit.Token);
                return;
            }
            catch (HttpRequestException)
            {
                limit.Token.ThrowIfCancellationRequested();
            }
        }
    }

    private static async Task<string> DockerAsync(params string[] args)
    {
        using var process = Process.Start(new ProcessStartInfo("docker", args) { RedirectStandardOutput = true })!;
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        process.ExitCode.ShouldBe(0, $"docker {args[0]}");
        return output.Trim();
    }

    // Keys, types and hashes come from what the app's own restore-blobs puts back.
    private async Task WriteExpectedAsync(string databaseKey, IReadOnlyDictionary<string, long> rows, IReadOnlyList<string> names)
    {
        var plain = Path.Combine(Scratch, "plain");
        var blobs = Path.Combine(Scratch, "restored");
        var objects = Path.Combine(LegacyEdgeRestoreTests.BucketFolder, BackupPrefix, "attachments", "g1");
        (await RestoreRunbook.DecryptAsync(LegacyEdgeRestoreTests.BucketFolder, plain, Passphrase)).ExitCode.ShouldBe(0);
        (await RestoreRunbook.RestoreBlobsAsync(objects, blobs, Passphrase)).ExitCode.ShouldBe(0);

        var store = new LocalDiskBlobStore(blobs);
        var attachments = new List<AttachmentRecord>();
        string? oneRecord = null;
        foreach (var item in await ListAsync($"{BackupPrefix}attachments/g1/"))
        {
            var key = item.Key[$"{BackupPrefix}attachments/g1/".Length..^".slbk".Length];
            var envelope = await File.ReadAllBytesAsync(Path.Combine(plain, item.Key[..^".slbk".Length]));
            var blob = (await store.GetAsync(key, CancellationToken.None))!;
            using var bytes = new MemoryStream();
            await using (blob.Content)
            {
                await blob.Content.CopyToAsync(bytes);
            }
            attachments.Add(new AttachmentRecord(item.Key, Hash(envelope), key, blob.ContentType, Hash(bytes.ToArray())));
            oneRecord = envelope.Length == OneMebibyte ? item.Key : oneRecord;
        }
        attachments.ShouldContain(a => a.Key.StartsWith("avatars/", StringComparison.Ordinal));
        attachments.ShouldContain(a => a.Key.StartsWith("link-previews/", StringComparison.Ordinal));

        var expected = new EdgeExpected(
            Passphrase,
            PassphraseForm,
            BackupPrefix,
            oneRecord.ShouldNotBeNull("no object's plaintext is exactly 1 MiB"),
            new ObjectRecord(databaseKey, Hash(await File.ReadAllBytesAsync(Path.Combine(plain, databaseKey[..^".slbk".Length])))),
            rows,
            names,
            attachments);
        await File.WriteAllTextAsync(
            Path.Combine(LegacyEdgeRestoreTests.FilesFolder, "expected.json"),
            JsonSerializer.Serialize(expected, new JsonSerializerOptions(JsonSerializerOptions.Web) { WriteIndented = true }) + "\n");
    }
}
