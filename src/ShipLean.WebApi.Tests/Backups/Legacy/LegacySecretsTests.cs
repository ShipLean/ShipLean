using System.Xml.Linq;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Backups.Config;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Backups.Legacy;

// The S3 secret key and passphrase an instance saved before the backup engine moved still open. The key ring
// (Files/keyring.xml) and the protected strings (Files/expected.json) were written by the app itself. They go back where
// the app keeps them, the data_protection_key table, and are opened by the app's own BackupSecrets, so the purpose, the
// application name and the key repository are all pinned.
[TestFixture]
public class LegacySecretsTests : ApiFixture
{
    protected override async Task BeforeHostStartAsync()
    {
        var ring = XDocument.Load(Path.Combine(LegacyBackupRestoreTests.FilesFolder, "keyring.xml"));
        await using var connection = await OpenDatabaseAsync();
        foreach (var key in ring.Root!.Elements())
        {
            await connection.ExecuteAsync(
                "INSERT INTO data_protection_key (friendly_name, xml) VALUES (@name, @xml)",
                new { name = $"key-{key.Attribute("id")!.Value}", xml = key.ToString(SaveOptions.DisableFormatting) });
        }
    }

    [Test]
    public async Task LegacySecrets_WhenOpenedWithTheOldKeyRing_ShouldGiveThePlainValues()
    {
        var secrets = (await LegacyBackupRestoreTests.ReadExpectedAsync()).Secrets;
        var protector = Host.Services.GetRequiredService<BackupSecrets>();

        secrets.Select(s => s.Name).ShouldBe(["s3SecretKey", "passphrase"]);
        foreach (var secret in secrets)
        {
            protector.TryUnprotect(secret.Protected).ShouldBe(secret.Plain, secret.Name);
        }
    }
}
