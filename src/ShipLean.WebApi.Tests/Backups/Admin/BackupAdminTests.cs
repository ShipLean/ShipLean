using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.Backups.Admin;
using ShipLean.Application.Features.Backups.Runs;
using ShipLean.Application.Storage;
using ShipLean.Backups;
using ShipLean.Contracts.Errors;
using ShipLean.LocalEnvironment.Database;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Backups;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Identity;

namespace ShipLean.WebApi.Tests.Backups.Admin;

// BackupAdmin and BackupConfigReader over the real backup_settings and backup_run rows. Each test gets its own database
// and host, because the settings row and the run log are one per instance.
[TestFixture]
public class BackupAdminTests
{
    private const string Passphrase = "correct horse battery staple";
    private const string Secret = "example-secret-not-a-real-key-7Hq2";
    private const string AccessKeyId = "SHIPLEANEXAMPLEKEY01";

    private static readonly DateTimeOffset Start = new(2026, 10, 24, 14, 0, 0, TimeSpan.Zero);

    private ClonedDatabase _database = null!;
    private ShipLeanHost _host = null!;
    private HttpClient _client = null!;
    private ApiClient _api = null!;
    private FakeTimeProvider _clock = null!;
    private RecordingDestinationFactory _destinations = null!;

    [SetUp]
    public async Task StartHost()
    {
        _database = await ShipLeanDatabase.CloneSeedAsync();
        _clock = new FakeTimeProvider(Start);
        _destinations = new RecordingDestinationFactory();
        StartHostWith(new Dictionary<string, string?>());
    }

    [TearDown]
    public async Task StopHost()
    {
        await StopHostOnlyAsync();
        await _database.DisposeAsync();
    }

    [Test]
    public async Task Save_WhenValuesNeedNormalising_ShouldStoreThemNormalised()
    {
        var body = SaveBody();
        var s3 = body["destination"]!["s3"]!;
        s3["endpointUrl"] = null;
        s3["region"] = " us-east-1 ";
        s3["bucket"] = " shiplean-backups ";
        s3["prefix"] = " nightly ";
        s3["forcePathStyle"] = false;
        s3["accessKeyId"] = "   ";
        s3["secretKey"] = "";

        await SaveAsync(body);

        var stored = (await ReadConfigAsync())!.Destination.S3!;
        stored.ShouldSatisfyAllConditions(
            () => stored.Region.ShouldBe("us-east-1"),
            () => stored.Bucket.ShouldBe("shiplean-backups"),
            () => stored.Prefix.ShouldBe("nightly/"),
            () => stored.ForcePathStyle.ShouldBeFalse(),
            () => stored.AccessKeyId.ShouldBeNull());
    }

    [Test]
    public async Task Save_WhenFirstWithoutPassphrase_ShouldFailOnPassphrase()
    {
        var body = SaveBody();
        body["passphrase"] = null;

        var error = await SaveErrorAsync(body);

        error.Field.ShouldBe("passphrase");
        (await ReadRowAsync()).ShouldBeNull();
    }

    [Test]
    public async Task Save_WhenPassphraseChanged_ShouldIncrementGeneration()
    {
        (await SaveAsync(SaveBody()))["passphraseGeneration"]!.GetValue<int>().ShouldBe(1);
        _clock.Advance(TimeSpan.FromMinutes(5));
        var keep = SaveBody();
        keep["passphrase"] = null;
        keep["destination"]!["s3"]!["secretKey"] = null;
        (await SaveAsync(keep))["passphraseGeneration"]!.GetValue<int>().ShouldBe(1);
        _clock.Advance(TimeSpan.FromMinutes(5));
        var same = SaveBody();
        (await SaveAsync(same))["passphraseGeneration"]!.GetValue<int>().ShouldBe(1);
        _clock.Advance(TimeSpan.FromMinutes(5));
        var changed = SaveBody();
        changed["passphrase"] = "a brand new passphrase for g2";

        var settings = await SaveAsync(changed);

        settings["passphraseGeneration"]!.GetValue<int>().ShouldBe(2);
        settings["passphraseSetAt"]!.GetValue<string>().ShouldBe("2026-10-24T14:15:00Z");
        var config = (await ReadConfigAsync())!;
        config.Passphrase.ShouldBe("a brand new passphrase for g2");
        config.PassphraseGeneration.ShouldBe(2);
    }

    [Test]
    public async Task Save_WhenSecretNull_ShouldKeepSaved()
    {
        await SaveAsync(SaveBody());
        _clock.Advance(TimeSpan.FromMinutes(1));
        var keep = SaveBody();
        keep["destination"]!["s3"]!["secretKey"] = null;
        keep["destination"]!["s3"]!["bucket"] = "shiplean-backups-2";
        keep["passphrase"] = null;

        var settings = await SaveAsync(keep);

        settings["destination"]!["s3"]!["secretKeyLast4"]!.GetValue<string>().ShouldBe("7Hq2");
        settings["destination"]!["s3"]!["bucket"]!.GetValue<string>().ShouldBe("shiplean-backups-2");
        var s3 = (await ReadConfigAsync())!.Destination.S3!;
        s3.SecretKey.ShouldBe(Secret);
        s3.AccessKeyId.ShouldBe(AccessKeyId);
    }

    [Test]
    public async Task Save_WhenSecretEmpty_ShouldUseDefaultChain()
    {
        await SaveAsync(SaveBody());
        _clock.Advance(TimeSpan.FromMinutes(1));
        var stillKeyed = SaveBody();
        stillKeyed["destination"]!["s3"]!["secretKey"] = "";
        (await SaveErrorAsync(stillKeyed)).Field.ShouldBe("destination.s3.accessKeyId");
        var cleared = SaveBody();
        cleared["destination"]!["s3"]!["secretKey"] = "";
        cleared["destination"]!["s3"]!["accessKeyId"] = null;

        var settings = await SaveAsync(cleared);

        settings["destination"]!["s3"]!["accessKeyId"].ShouldBeNull();
        settings["destination"]!["s3"]!["secretKeyLast4"].ShouldBeNull();
        var s3 = (await ReadConfigAsync())!.Destination.S3!;
        s3.AccessKeyId.ShouldBeNull();
        s3.SecretKey.ShouldBeNull();
        (await ReadRowAsync())!.DestinationSecret.ShouldBeNull();
    }

    [TestCase(null, "us-east-1x", Description = "Amazon S3 needs a region from the AWS list")]
    [TestCase("https://ceph.example.internal:7480", "", Description = "an endpoint needs a signing region")]
    [TestCase("https://ceph.example.internal:7480", "us east 1", Description = "a signing region is one word")]
    public async Task Save_WhenRegionAndEndpoint_ShouldFail(string? endpoint, string region)
    {
        var body = SaveBody();
        body["destination"]!["s3"]!["endpointUrl"] = endpoint;
        body["destination"]!["s3"]!["region"] = region;

        var error = await SaveErrorAsync(body);

        error.Field.ShouldBe("destination.s3.region");
        (await ReadRowAsync()).ShouldBeNull();
    }

    [TestCase("https://admin:hunter2-password@ceph.example.internal:7480")]
    [TestCase("https://ceph.example.internal:7480/?token=hunter2-password")]
    [TestCase("ftp://ceph.example.internal/hunter2-password")]
    [TestCase("ceph.example.internal/hunter2-password")]
    public async Task Save_WhenEndpointHasUserInfo_ShouldFail(string endpoint)
    {
        var body = SaveBody();
        body["destination"]!["s3"]!["endpointUrl"] = endpoint;

        var error = await SaveErrorAsync(body);

        error.Field.ShouldBe("destination.s3.endpointUrl");
        error.Error.ShouldNotContain("hunter2");
        (await ReadRowAsync()).ShouldBeNull();
    }

    [Test]
    public async Task Save_WhenCronTooOften_ShouldFailOnCron()
    {
        var body = SaveBody();
        body["cron"] = "*/30 * * * *";

        var error = await SaveErrorAsync(body);

        error.Field.ShouldBe("cron");
        error.Error.ShouldBe("Runs must be at least 1 hour apart.");
        (await ReadRowAsync()).ShouldBeNull();
    }

    [TestCase("cron", "cron")]
    [TestCase("destination", "destination")]
    [TestCase("destination.s3", "destination.s3")]
    [TestCase("destination.s3.bucket", "destination.s3.bucket")]
    [TestCase("destination.s3.region", "destination.s3.region")]
    public async Task Save_WhenFieldNull_ShouldFailOnItsPath(string path, string field)
    {
        var body = SaveBody();
        var parts = path.Split('.');
        var parent = parts[..^1].Aggregate((JsonNode)body, (node, part) => node[part]!);
        parent[parts[^1]] = null;

        var error = await SaveErrorAsync(body);

        error.Field.ShouldBe(field);
    }

    [TestCase(0)]
    [TestCase(366)]
    public async Task Save_WhenKeepCountOutOfRange_ShouldFailOnKeepCount(int keepCount)
    {
        var body = SaveBody();
        body["keepCount"] = keepCount;

        (await SaveErrorAsync(body)).Field.ShouldBe("keepCount");
    }

    [TestCase("short pass")]
    [TestCase("            ")]
    public async Task Save_WhenPassphraseTooWeak_ShouldFailOnPassphrase(string passphrase)
    {
        var body = SaveBody();
        body["passphrase"] = passphrase;

        (await SaveErrorAsync(body)).Field.ShouldBe("passphrase");
    }

    [TestCase("Shiplean-Backups")]
    [TestCase("ab")]
    [TestCase("shiplean..backups")]
    [TestCase("192.168.1.10")]
    [TestCase("xn--backups")]
    [TestCase("backups-s3alias")]
    public async Task Save_WhenBucketBreaksS3Rules_ShouldFailOnBucket(string bucket)
    {
        var body = SaveBody();
        body["destination"]!["s3"]!["bucket"] = bucket;

        (await SaveErrorAsync(body)).Field.ShouldBe("destination.s3.bucket");
    }

    [TestCase("backups", "backups/")]
    [TestCase("shiplean/prod", "shiplean/prod/")]
    [TestCase("shiplean/", "shiplean/")]
    [TestCase("", "")]
    public async Task Save_WhenPrefixGiven_ShouldEndInSlash(string prefix, string expected)
    {
        var body = SaveBody();
        body["destination"]!["s3"]!["prefix"] = prefix;

        var settings = await SaveAsync(body);

        settings["destination"]!["s3"]!["prefix"]!.GetValue<string>().ShouldBe(expected);
        (await ReadConfigAsync())!.Destination.S3!.Prefix.ShouldBe(expected);
    }

    [Test]
    public async Task Get_WhenSaved_ShouldShowLastFourOnly()
    {
        await SaveAsync(SaveBody());

        using var response = await _api.GetAsync("api/instance/backups");

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        var s3 = JsonNode.Parse(text)!["destination"]!["s3"]!;
        s3["secretKeyLast4"]!.GetValue<string>().ShouldBe("7Hq2");
        s3["accessKeyId"]!.GetValue<string>().ShouldBe(AccessKeyId);
        text.ShouldNotContain(Secret);
        text.ShouldNotContain(Passphrase);
        await using var connection = await _database.OpenAsync();
        var stored = await connection.QuerySingleAsync<(string Secret, string Passphrase, string Destination)>(
            "SELECT destination_secret, passphrase, destination::text FROM backup_settings");
        stored.Secret.ShouldNotContain(Secret);
        stored.Passphrase.ShouldNotContain(Passphrase);
        stored.Destination.ShouldNotContain(Secret);
        var protector = _host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("ShipLean.Instance.Backups.Secret.v1");
        protector.Unprotect(stored.Secret).ShouldBe(Secret);
        protector.Unprotect(stored.Passphrase).ShouldBe(Passphrase);
    }

    [Test]
    public async Task Get_WhenLastRunFailed_ShouldBeFailing()
    {
        await SaveAsync(SaveBody());
        await using (var succeeded = await StartManualAsync())
        {
            (await succeeded.SucceedAsync()).ShouldBeTrue();
        }
        (await GetAsync())["health"]!.GetValue<string>().ShouldBe("ok");
        _clock.Advance(TimeSpan.FromMinutes(1));
        await using (var failed = await StartManualAsync())
        {
            (await GetAsync())["health"]!.GetValue<string>().ShouldBe("running");
            _clock.Advance(TimeSpan.FromSeconds(9));
            (await failed.FailAsync("The bucket refused the upload: Access Denied (403).")).ShouldBeTrue();
        }

        var settings = await GetAsync();

        settings["health"]!.GetValue<string>().ShouldBe("failing");
        var run = settings["runs"]![0]!;
        run["state"]!.GetValue<string>().ShouldBe("failed");
        run["error"]!.GetValue<string>().ShouldBe("The bucket refused the upload: Access Denied (403).");
        run["durationLabel"]!.GetValue<string>().ShouldBe("9s");
        run["startedBy"]!["id"]!.GetValue<Guid>().ShouldBe(SeedIds.Users.Joel);
        settings["lastSuccessAt"]!.GetValue<string>().ShouldBe("2026-10-24T14:00:00Z");
    }

    [Test]
    public async Task Get_WhenRunningRowHasNoLease_ShouldBeFailing()
    {
        await SaveAsync(SaveBody());
        await using (var connection = await _database.OpenAsync())
        {
            await connection.ExecuteAsync(
                "INSERT INTO backup_run (id, trigger, state, started_at, started_by, destination_id) VALUES (@id, 'manual', 'running', @at, @by, 'gone')",
                new { id = Guid.NewGuid(), at = Start, by = SeedIds.Users.Joel });
        }

        var settings = await GetAsync();

        settings["health"]!.GetValue<string>().ShouldBe("failing");
        settings["runs"]![0]!["state"]!.GetValue<string>().ShouldBe("running");
    }

    [Test]
    public async Task Get_WhenPastDue_ShouldBeOverdue()
    {
        await SaveAsync(SaveBody());
        (await GetAsync())["health"]!.GetValue<string>().ShouldBe("neverRun");
        using (var run = await _api.PostJsonAsync("api/instance/backups/run"))
        {
            run.StatusCode.ShouldBe(HttpStatusCode.Accepted, await run.Content.ReadAsStringAsync());
        }
        (await GetAsync())["health"]!.GetValue<string>().ShouldBe("ok");
        // The next occurrence is 2026-10-25 02:00; overdue an hour after it with no success since.
        _clock.SetUtcNow(new DateTimeOffset(2026, 10, 25, 2, 59, 59, TimeSpan.Zero));
        (await GetAsync())["health"]!.GetValue<string>().ShouldBe("ok");
        _clock.SetUtcNow(new DateTimeOffset(2026, 10, 25, 3, 0, 0, TimeSpan.Zero));
        (await GetAsync())["health"]!.GetValue<string>().ShouldBe("overdue");
        // A success clears it until the occurrence after the success (2026-10-26 02:00) is an hour late.
        using (var run = await _api.PostJsonAsync("api/instance/backups/run"))
        {
            run.StatusCode.ShouldBe(HttpStatusCode.Accepted, await run.Content.ReadAsStringAsync());
        }
        (await GetAsync())["health"]!.GetValue<string>().ShouldBe("ok");
        _clock.SetUtcNow(new DateTimeOffset(2026, 10, 26, 2, 59, 59, TimeSpan.Zero));
        (await GetAsync())["health"]!.GetValue<string>().ShouldBe("ok");
        _clock.SetUtcNow(new DateTimeOffset(2026, 10, 26, 3, 0, 0, TimeSpan.Zero));

        (await GetAsync())["health"]!.GetValue<string>().ShouldBe("overdue");
    }

    [Test]
    public async Task Get_WhenBlobStoreSameDatabase_ShouldMarkInDatabaseBackup()
    {
        (await GetAsync())["attachmentStore"]!["inDatabaseBackup"]!.GetValue<bool>().ShouldBeFalse();
        await StopHostOnlyAsync();
        StartHostWith(new Dictionary<string, string?> { [BlobStoreServices.DbConnectionKey] = _database.ConnectionString });
        await SaveAsync(SaveBody());

        var store = (await GetAsync())["attachmentStore"]!;

        store["kind"]!.GetValue<string>().ShouldBe("postgres");
        store["inDatabaseBackup"]!.GetValue<bool>().ShouldBeTrue();
        (await ReadRowAsync())!.IncludeAttachments.ShouldBeTrue();
        (await ReadConfigAsync())!.IncludeFiles.ShouldBeFalse();
    }

    [Test]
    public async Task Save_WhenConcurrentPassphraseChanges_ShouldGiveDistinctGenerationsOrConflict()
    {
        await SaveAsync(SaveBody());
        _clock.Advance(TimeSpan.FromMinutes(1));

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i =>
        {
            var body = SaveBody();
            body["passphrase"] = $"concurrent passphrase number {i}";
            using var response = await _api.PutJsonAsync("api/instance/backups", body);
            return (response.StatusCode, Text: await response.Content.ReadAsStringAsync());
        }));

        var saved = responses.Where(r => r.StatusCode == HttpStatusCode.OK).Select(r => JsonNode.Parse(r.Text)!["passphraseGeneration"]!.GetValue<int>()).ToList();
        var conflicts = responses.Where(r => r.StatusCode == HttpStatusCode.Conflict).ToList();
        (saved.Count + conflicts.Count).ShouldBe(6, string.Join("\n", responses.Select(r => r.Text)));
        saved.ShouldNotBeEmpty();
        saved.ShouldBeUnique();
        conflicts.ShouldAllBe(r => r.Text.Contains(BackupAdmin.ConflictMessage));
        (await ReadRowAsync())!.PassphraseGeneration.ShouldBe(1 + saved.Count);
    }

    [Test]
    public async Task Test_WhenSecretNull_ShouldUseSaved()
    {
        await SaveAsync(SaveBody());
        var destination = SaveBody()["destination"]!.DeepClone();
        destination["s3"]!["secretKey"] = null;

        using var response = await _api.PostJsonAsync("api/instance/backups/test", destination);

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        JsonNode.Parse(text)!["ok"]!.GetValue<bool>().ShouldBeTrue(text);
        var s3 = _destinations.Configs.ShouldHaveSingleItem().S3!;
        s3.SecretKey.ShouldBe(Secret);
        s3.AccessKeyId.ShouldBe(AccessKeyId);
    }

    [Test]
    public async Task Test_WhenProbeFails_ShouldReturnTheFailedStep()
    {
        _destinations.Destination.Fail(BackupProbeResult.ReadStep);

        using var response = await _api.PostJsonAsync("api/instance/backups/test", SaveBody()["destination"]!.DeepClone());

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        var result = JsonNode.Parse(text)!;
        result["ok"]!.GetValue<bool>().ShouldBeFalse();
        result["step"]!.GetValue<string>().ShouldBe("read");
        _destinations.Configs.ShouldHaveSingleItem().S3!.SecretKey.ShouldBe(Secret);
    }

    [Test]
    public async Task CronPreview_WhenCronNull_ShouldBeInvalid()
    {
        using var response = await _api.PostJsonAsync("api/instance/backups/cron-preview", new JsonObject { ["cron"] = null });

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        JsonNode.Parse(text)!["valid"]!.GetValue<bool>().ShouldBeFalse();
    }

    [Test]
    public async Task Save_WhenSavedSecretsUnreadable_ShouldAcceptNewOnes()
    {
        await SaveAsync(SaveBody());
        await MakeSavedSecretsUnreadableAsync();
        _clock.Advance(TimeSpan.FromMinutes(1));
        var retyped = SaveBody();
        retyped["destination"]!["s3"]!["secretKey"] = "a-new-secret-key-after-key-loss-9Zx1";

        var settings = await SaveAsync(retyped);

        settings["passphraseGeneration"]!.GetValue<int>().ShouldBe(2);
        settings["destination"]!["s3"]!["secretKeyLast4"]!.GetValue<string>().ShouldBe("9Zx1");
        var config = (await ReadConfigAsync())!;
        config.Passphrase.ShouldBe(Passphrase);
        config.PassphraseGeneration.ShouldBe(2);
        config.Destination.S3!.SecretKey.ShouldBe("a-new-secret-key-after-key-loss-9Zx1");
    }

    [Test]
    public async Task Test_WhenSavedSecretUnreadable_ShouldFailOnSecretKey()
    {
        await SaveAsync(SaveBody());
        await MakeSavedSecretsUnreadableAsync();
        var destination = SaveBody()["destination"]!.DeepClone();
        destination["s3"]!["secretKey"] = null;

        using var response = await _api.PostJsonAsync("api/instance/backups/test", destination);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("destination.s3.secretKey");
        _destinations.Configs.ShouldBeEmpty();
    }

    [Test]
    public async Task Save_WhenEndpointEndsInSlash_ShouldKeepOneDestinationId()
    {
        await SaveAsync(SaveBody());
        var before = BackupDestinationId.Of((await ReadConfigAsync())!.Destination);
        _clock.Advance(TimeSpan.FromMinutes(1));
        var slashed = SaveBody();
        slashed["destination"]!["s3"]!["endpointUrl"] = "https://ceph.example.internal:7480/";

        var settings = await SaveAsync(slashed);

        settings["destination"]!["s3"]!["endpointUrl"]!.GetValue<string>().ShouldBe("https://ceph.example.internal:7480");
        BackupDestinationId.Of((await ReadConfigAsync())!.Destination).ShouldBe(before);
    }

    [Test]
    public async Task Reader_WhenSaved_ShouldReturnDecryptedConfig()
    {
        (await ReadConfigAsync()).ShouldBeNull();
        await SaveAsync(SaveBody());

        var config = (await ReadConfigAsync())!;

        var expected = new BackupDestinationConfig("s3", new S3DestinationConfig(
            "us-east-1", "https://ceph.example.internal:7480", "shiplean-backups", "shiplean/", true, AccessKeyId, Secret));
        config.Destination.ShouldBe(expected);
        BackupDestinationId.Of(config.Destination).ShouldBe(BackupDestinationId.Of(expected));
        config.Passphrase.ShouldBe(Passphrase);
        config.PassphraseGeneration.ShouldBe(1);
        config.Enabled.ShouldBeTrue();
        config.Cron.ShouldBe("0 2 * * *");
        config.KeepCount.ShouldBe(14);
        (await ReadRowAsync())!.IncludeAttachments.ShouldBeTrue();
        config.IncludeFiles.ShouldBeTrue();
        config.UpdatedAt.ShouldBe(Start);
    }

    // Mutation: pass TimeZoneInfo.Utc instead of viewerZone.Zone to the Relative call in BackupRunLabels.
    [Test]
    public async Task BackupRuns_WhenViewerIsInBangkok_ShouldDateARunByTheBangkokDay()
    {
        await SaveAsync(SaveBody());
        await using (var run = await StartManualAsync())
        {
            (await run.SucceedAsync()).ShouldBeTrue();
        }
        await using (var connection = await _database.OpenAsync())
        {
            await connection.ExecuteAsync("UPDATE backup_run SET started_at = @at", new { at = ViewerZoneTestData.LateEveningUtc });
        }
        // A viewer of its own, an instance admin: the seeded users' zones are never touched.
        TestUser viewer;
        await using (var connection = await _database.OpenAsync())
        {
            viewer = TestUser.Of(await new ShipLean.TestSupport.Builders.AppUserBuilder().Admin().InsertAsync(connection));
        }
        await ViewerZoneArrange.SetAsync(_api, viewer, ViewerZoneTestData.BangkokId);

        using var read = await _api.ActingAs(viewer).GetAsync("api/instance/backups");
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var label = JsonNode.Parse(await read.Content.ReadAsStringAsync())!["runs"]![0]!["startedLabel"]!.GetValue<string>();

        // 20:00 UTC is 03:00 the next day in Bangkok; two years old, so the label is the short day with its year.
        var bangkokDay = ViewerZoneTestData.LateEveningUtc.ToOffset(TimeSpan.FromHours(7)).ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var utcDay = ViewerZoneTestData.LateEveningUtc.ToOffset(TimeSpan.Zero).ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        bangkokDay.ShouldNotBe(utcDay);
        label.ShouldBe(bangkokDay);
    }

    private const string DestinationCases = nameof(DestinationRules);
    private const string SaveOnlyCases = nameof(SaveOnlyRules);

    // Each change is merged into the pinned save body: objects merge, anything else (null included) replaces.
    private static IEnumerable<TestCaseData> DestinationRules()
    {
        yield return Rule("no S3 settings", """{"destination":{"s3":null}}""", "destination.s3", "Enter the S3 settings.");
        yield return Rule("bucket", """{"destination":{"s3":{"bucket":" "}}}""", "destination.s3.bucket", "Enter the bucket name.");
        yield return Rule("endpoint", """{"destination":{"s3":{"endpointUrl":"ceph"}}}""", "destination.s3.endpointUrl",
            "The endpoint must be an absolute http or https address.");
        yield return Rule("region", """{"destination":{"s3":{"endpointUrl":null,"region":null}}}""", "destination.s3.region",
            "Choose an AWS region, or enter the endpoint of an S3-compatible store.");
        yield return Rule("prefix", """{"destination":{"s3":{"prefix":"/a"}}}""", "destination.s3.prefix",
            "The prefix is at most 256 characters, doesn't start with / and has no empty folder (//).");
        yield return Rule("access key ID", """{"destination":{"s3":{"accessKeyId":"a b"}}}""", "destination.s3.accessKeyId",
            "The access key ID must be one line of at most 256 characters with no spaces.");
        yield return Rule("secret key", """{"destination":{"s3":{"secretKey":"a b"}}}""", "destination.s3.secretKey",
            "The secret key must be one line of at most 256 characters with no spaces.");
        yield return Rule("secret without ID", """{"destination":{"s3":{"accessKeyId":null}}}""", "destination.s3.accessKeyId",
            "Enter the access key ID that goes with this secret key.");
        yield return Rule("cleared secret with ID", """{"destination":{"s3":{"secretKey":""}}}""", "destination.s3.accessKeyId",
            "Remove the access key ID too: with no keys, the AWS default credential chain is used.");
        yield return Rule("bucket before endpoint", """{"destination":{"s3":{"bucket":"ab","endpointUrl":"ceph"}}}""", "destination.s3.bucket",
            "A bucket name is 3 to 63 lowercase letters, digits, dots and hyphens, and starts and ends with a letter or digit.");
        yield return Rule("region before prefix", """{"destination":{"s3":{"endpointUrl":null,"region":"x","prefix":"/a"}}}""",
            "destination.s3.region", "Choose an AWS region, or enter the endpoint of an S3-compatible store.");
        yield return Rule("kept secret, none saved", """{"destination":{"s3":{"secretKey":null}}}""", "destination.s3.secretKey",
            "Enter the secret key for this access key ID.");
    }

    // Test connection sends the destination itself, so a missing one is a Save case only. An unknown provider has no
    // case: the request body is refused before any rule sees it.
    private static IEnumerable<TestCaseData> SaveOnlyRules()
    {
        yield return Rule("no destination", """{"destination":null}""", "destination", "Choose where backups go.");
        yield return Rule("no cron", """{"cron":null}""", "cron", "Enter 5 fields: minute, hour, day of month, month and day of week.");
        yield return Rule("bad cron", """{"cron":"61 * * * *"}""", "cron",
            "Check each field: minute 0-59, hour 0-23, day of month 1-31, month 1-12 and day of week 0-6.");
        yield return Rule("keep count", """{"keepCount":0}""", "keepCount", "Keep between 1 and 365 backups.");
        yield return Rule("no passphrase", """{"passphrase":null}""", "passphrase", "Set a passphrase: every backup is encrypted with it.");
        yield return Rule("short passphrase", """{"passphrase":"short"}""", "passphrase", "The passphrase must be 12 to 256 characters.");
        yield return Rule("destination before cron", """{"destination":{"s3":{"bucket":""}},"cron":"x"}""",
            "destination.s3.bucket", "Enter the bucket name.");
        yield return Rule("cron before keep count", """{"cron":"*/30 * * * *","keepCount":0}""", "cron", "Runs must be at least 1 hour apart.");
        yield return Rule("keep count before passphrase", """{"keepCount":0,"passphrase":"x"}""", "keepCount", "Keep between 1 and 365 backups.");
        yield return Rule("passphrase before kept secret", """{"passphrase":"x","destination":{"s3":{"secretKey":null}}}""",
            "passphrase", "The passphrase must be 12 to 256 characters.");
    }

    [TestCaseSource(DestinationCases)]
    [TestCaseSource(SaveOnlyCases)]
    public async Task Save_WhenARuleFails_ShouldNameTodaysField(string change, string field, string message)
    {
        var body = SaveBody();
        Merge(body, JsonNode.Parse(change)!.AsObject());

        var error = await SaveErrorAsync(body);

        error.Field.ShouldBe(field);
        error.Error.ShouldBe(message);
        (await ReadRowAsync()).ShouldBeNull();
    }

    [TestCaseSource(DestinationCases)]
    public async Task Test_WhenARuleFails_ShouldNameTodaysField(string change, string field, string message)
    {
        var body = SaveBody();
        Merge(body, JsonNode.Parse(change)!.AsObject());

        using var response = await _api.PostJsonAsync("api/instance/backups/test", body["destination"]?.DeepClone());

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Field.ShouldBe(field);
        error.Error.ShouldBe(message);
        _destinations.Configs.ShouldBeEmpty();
    }

    // A saved secret that can't be read doesn't stop a save that keeps it, so the other rules answer as they would anyway.
    [Test]
    public async Task Save_WhenARuleFailsAndTheSavedSecretIsUnreadable_ShouldNameTodaysField()
    {
        await SaveAsync(SaveBody());
        await MakeSavedSecretsUnreadableAsync();
        var body = SaveBody();
        body["destination"]!["s3"]!["secretKey"] = null;
        body["cron"] = "x";

        var error = await SaveErrorAsync(body);

        error.Field.ShouldBe("cron");
    }

    [TestCase("bucket", "destination.s3.bucket")]
    [TestCase("accessKeyId", "destination.s3.accessKeyId")]
    public async Task Test_WhenARuleFailsAndTheSavedSecretIsUnreadable_ShouldNameTodaysField(string property, string field)
    {
        await SaveAsync(SaveBody());
        await MakeSavedSecretsUnreadableAsync();
        var destination = SaveBody()["destination"]!.DeepClone();
        destination["s3"]!["secretKey"] = null;
        destination["s3"]![property] = property == "bucket" ? "" : null;

        using var response = await _api.PostJsonAsync("api/instance/backups/test", destination);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Field.ShouldBe(field);
    }

    [TestCase("notConfigured")]
    [TestCase("neverRun")]
    [TestCase("running")]
    [TestCase("failing")]
    [TestCase("abandoned")]
    [TestCase("ok")]
    [TestCase("overdue")]
    [TestCase("switched off")]
    public async Task Get_WhenHealthIsX_ShouldSendTodaysValue(string situation)
    {
        if (situation != "notConfigured")
        {
            var body = SaveBody();
            body["enabled"] = situation != "switched off";
            await SaveAsync(body);
        }
        await using var run = situation is "running" or "failing" or "ok" or "overdue" or "switched off" ? await StartManualAsync() : null;
        if (situation is "ok" or "overdue" or "switched off")
        {
            (await run!.SucceedAsync()).ShouldBeTrue();
        }
        if (situation == "failing")
        {
            (await run!.FailAsync("The bucket refused the upload.")).ShouldBeTrue();
        }
        if (situation == "abandoned")
        {
            await using var connection = await _database.OpenAsync();
            await connection.ExecuteAsync(
                "INSERT INTO backup_run (id, trigger, state, started_at, started_by, destination_id) VALUES (@id, 'manual', 'running', @at, @by, 'gone')",
                new { id = Guid.NewGuid(), at = Start, by = SeedIds.Users.Joel });
        }
        if (situation is "overdue" or "switched off")
        {
            _clock.Advance(TimeSpan.FromDays(3));
        }

        var settings = await GetAsync();

        var expected = situation switch { "abandoned" => "failing", "switched off" => "ok", _ => situation };
        settings["health"]!.GetValue<string>().ShouldBe(expected);
    }

    // The engine is the backup package: ShipLean encrypts, dumps and uploads nothing itself.
    [Test]
    public void Repository_WhenScanned_ShouldHoldNoSecondBackupEngine()
    {
        var folders = Directory.GetDirectories(Path.Combine(RepoPaths.Root, "src"))
            .Select(project => Path.Combine(project, "Features", "Backups"))
            .Where(Directory.Exists)
            .ToList();
        var planted = Directory.CreateTempSubdirectory("second-engine-");
        string[] engine =
        [
            "using var aes = new AesGcm(key, 16);", "new ProcessStartInfo(\"pg_dump\")", "Process.Start(tool);", "var tool = \"pg_dump\";",
            "client.PutObjectAsync(request)", "new TransferUtility(client)", "client.InitiateMultipartUploadAsync(request)",
        ];
        try
        {
            foreach (var (line, index) in engine.Select((line, index) => (line, index)))
            {
                File.WriteAllText(Path.Combine(planted.FullName, $"{index}.cs"), line);
            }

            EngineFiles([planted.FullName]).Count.ShouldBe(engine.Length);
        }
        finally
        {
            planted.Delete(recursive: true);
        }

        folders.SelectMany(Sources).ShouldContain(file => file.EndsWith("BackupAdmin.cs", StringComparison.Ordinal));
        EngineFiles(folders).ShouldBeEmpty();
    }

    private static IEnumerable<string> Sources(string folder) => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories);

    private static List<string> EngineFiles(IEnumerable<string> folders)
        => folders.SelectMany(Sources)
            .Where(file => Regex.IsMatch(
                File.ReadAllText(file),
                """AesGcm|ProcessStartInfo|Process\.Start|"pg_dump|PutObject(Async|Request)|TransferUtility|MultipartUpload""",
                RegexOptions.CultureInvariant,
                TimeSpan.FromSeconds(5)))
            .ToList();

    private static TestCaseData Rule(string name, string change, string field, string message)
        => new TestCaseData(change, field, message).SetArgDisplayNames(name);

    private static void Merge(JsonObject into, JsonObject change)
    {
        foreach (var (key, value) in change)
        {
            if (value is JsonObject inner && into[key] is JsonObject target)
            {
                Merge(target, inner);
            }
            else
            {
                into[key] = value?.DeepClone();
            }
        }
    }

    private static JsonObject SaveBody()
        => JsonNode.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "PinnedShapes", "backup-save.json")))!["first"]!
            .DeepClone().AsObject();

    private void StartHostWith(IReadOnlyDictionary<string, string?> settings)
    {
        _host = ShipLeanHost.Start(_database.ConnectionString, TestUser.Joel, services =>
        {
            services.AddSingleton<TimeProvider>(_clock);
            services.RemoveAll<IBackupDestinationFactory>();
            services.AddSingleton<IBackupDestinationFactory>(_destinations);
            // Run now finishes before the 202 comes back, so the health checks after it never race the worker.
            services.RemoveAll<IBackupTrigger>();
            services.AddSingleton<IBackupTrigger, FakeBackupTrigger>();
        }, settings: settings);
        _client = _host.CreateClient();
        _api = new ApiClient(_client);
        _host.ActAs(SeedIds.Users.Joel);
    }

    private async Task StopHostOnlyAsync()
    {
        _client.Dispose();
        await _host.DisposeAsync();
    }

    private async Task<JsonNode> SaveAsync(JsonNode body)
    {
        using var response = await _api.PutJsonAsync("api/instance/backups", body);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonNode.Parse(text)!;
    }

    private async Task<ApiError> SaveErrorAsync(JsonNode body)
    {
        using var response = await _api.PutJsonAsync("api/instance/backups", body);
        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        return error;
    }

    private async Task<JsonNode> GetAsync()
    {
        using var response = await _api.GetAsync("api/instance/backups");
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonNode.Parse(text)!;
    }

    // As if the Data Protection key ring that protected them were lost: ciphertext no key opens.
    private async Task MakeSavedSecretsUnreadableAsync()
    {
        await using var connection = await _database.OpenAsync();
        await connection.ExecuteAsync("UPDATE backup_settings SET passphrase = 'CfDJ8unreadable', destination_secret = 'CfDJ8unreadable'");
    }

    private Task<BackupSettingsRow?> ReadRowAsync() => _host.Services.GetRequiredService<BackupSettingsRows>().ReadAsync();

    private Task<BackupConfig?> ReadConfigAsync() => _host.Services.GetRequiredService<IBackupConfigReader>().ReadAsync(CancellationToken.None);

    private Task<BackupRunRows> StartManualAsync() => BackupRunRows.StartManualAsync(_database.ConnectionString, _clock);
}
