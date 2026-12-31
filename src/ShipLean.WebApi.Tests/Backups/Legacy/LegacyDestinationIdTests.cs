using System.Net;
using System.Text.Json.Nodes;
using Dapper;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Backups.Legacy;

// The destination id an existing instance has on its runs, as a literal: retention only prunes runs whose id matches the
// saved destination's, so a changed id would keep old backups for ever. The settings are those of the first legacy
// recording. Nothing listens there; the id is on the run row as soon as the run starts.
[TestFixture]
public class LegacyDestinationIdTests : ApiFixture
{
    private const string RecordedId = "a5c03413cab9fbac79867269c41e8777f5cd85c3c1091ee41c3f5c52b44c7d41";

    [Test]
    public async Task LegacyDestinationId_WhenARunStartsWithTheRecordedSettings_ShouldBeTheRecordedId()
    {
        var destination = new JsonObject
        {
            ["region"] = "us-east-1",
            ["endpointUrl"] = "http://127.0.0.1:56905",
            ["bucket"] = "shiplean-test-306feb5c1c90439a9a8ac028f4",
            ["prefix"] = "backups/e2e/",
            ["forcePathStyle"] = true,
            ["accessKeyId"] = "sample-access-key",
            ["secretKey"] = "sample-secret-key",
        };
        using var saved = await Api.PutJsonAsync("api/instance/backups", new JsonObject
        {
            ["enabled"] = true,
            ["destination"] = new JsonObject { ["provider"] = "s3", ["s3"] = destination },
            ["cron"] = "0 2 * * *",
            ["keepCount"] = 14,
            ["includeAttachments"] = false,
            ["passphrase"] = "destination id passphrase",
        });
        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());

        using var started = await Api.PostJsonAsync("api/instance/backups/run");

        started.StatusCode.ShouldBe(HttpStatusCode.Accepted, await started.Content.ReadAsStringAsync());
        await using var connection = await OpenDatabaseAsync();
        (await connection.QueryAsync<string>("SELECT destination_id FROM backup_run")).ShouldBe([RecordedId]);
        (await LegacyBackupRestoreTests.ReadExpectedAsync()).Destination.Id.ShouldBe(RecordedId);
    }
}
