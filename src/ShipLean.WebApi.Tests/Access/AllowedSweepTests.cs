using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Features.Backups.Admin;
using ShipLean.Application.Features.Instance.AgentConnections;
using ShipLean.Contracts.Agents.Cursor;
using ShipLean.TestSupport.Cursor;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts.Backups.Dtos;
using ShipLean.Contracts.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;
using ShipLean.TestSupport.Backups;
using ShipLean.TestSupport.Builders;
using ShipLean.LocalEnvironment.Blobs;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Inspection.Wiring;
using ShipLean.WebApi.Tests.Instance.AgentConnections;
using ShipLean.WebApi.Tests.Prompts;
using ShipLean.WebApi.Tests.Retros.Api;
using ShipLean.WebApi.Tests.TaskChanges.Http;
using ShipLean.WebApi.Tests.Videos;

namespace ShipLean.WebApi.Tests.Access;

// The allowed leg is its own fixture, so its own database: a row that deletes or archives its entity would otherwise
// remove what the refused legs read, and their 404 would pass without any access check. A destructive row points at a
// seed entity that no other row uses (docs/auth.md).
[TestFixture]
public class AllowedSweepTests : ApiFixture
{
    // Seeded attachments are rows only; their bytes go into an in-memory blob store so a download row can succeed.
    // The backup routes answer 503 not_configured until an instance has backups set up, and the allowed leg refuses a
    // 5xx: the host answers them from the pinned shapes, since the sweep checks access, not backup configuration.
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.AddSingleton<IBlobStore, InMemoryBlobStore>();
        services.Replace(ServiceDescriptor.Singleton<ICursorAgentsApi>(new FakeCursorApi()));
        InspectionSweepHost.UseFakeSource(services);
        services.RemoveAll<IBackupAdmin>();
        services.AddSingleton<IBackupAdmin>(new FakeBackupAdmin(
            get: () => FakeBackupAdmin.Pinned<BackupSettingsDto>("backup-settings.json", "configured"),
            save: _ => FakeBackupAdmin.Pinned<BackupSettingsDto>("backup-settings.json", "configured"),
            test: _ => FakeBackupAdmin.Pinned<BackupTestResultDto>("backup-test-result.json", "ok"),
            previewCron: _ => FakeBackupAdmin.Pinned<CronPreviewDto>("backup-cron-preview.json", "valid"),
            runNow: () => FakeBackupAdmin.Pinned<BackupRunDto>("backup-run.json", "running")));
    };

    // The YouTube routes answer 404 while no OAuth client is set, and the allowed leg refuses a 404 (Y3): the host has one, from the environment's names.
    // The Inspection routes answer 404 while Inspection is off (the instance, then the project): InspectionSweepHost turns both on.
    protected override IReadOnlyDictionary<string, string?> HostSettings => new Dictionary<string, string?>(InspectionSweepHost.Settings)
    {
        ["SHIPLEAN_YOUTUBE_CLIENT_ID"] = "sweep-client.apps.example",
        ["SHIPLEAN_YOUTUBE_CLIENT_SECRET"] = "sweep-client-secret",
    };

    [OneTimeSetUp]
    public async Task TurnOnShipInspection()
    {
        await using var connection = await OpenDatabaseAsync();
        await InspectionSweepHost.TurnOnShipAsync(connection);
    }

    // The Findings read answers findings_disabled (403) while the project has Findings off, and no seed project has it on.
    [OneTimeSetUp]
    public async Task TurnOnShipFindings()
    {
        await using var connection = await OpenDatabaseAsync();
        await ProjectFindings.SetEnabledAsync(connection, SeedIds.Projects.Ship, "ShipLean");
    }

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());

    // The demo logo GET answers 404 for a project with no logo, and the allowed leg refuses a 404: SHIP gets one (B1). The DELETE row comes after the GET row.
    [OneTimeSetUp]
    public async Task InsertDemoLogoSweepRow()
    {
        var blobs = Host.Services.GetRequiredService<IBlobStore>();
        const string key = "demo-logos/sweep/logo";
        await blobs.PutAsync(key, new MemoryStream("<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray()), "image/svg+xml", CancellationToken.None);
        await using var connection = await OpenDatabaseAsync();
        await Dapper.SqlMapper.ExecuteAsync(connection,
            "INSERT INTO project_demo_settings (project_id, logo_blob, logo_version) VALUES (@project, @key, 1) ON CONFLICT (project_id) DO UPDATE SET logo_blob = @key",
            new { project = SeedIds.Projects.Ship, key });
    }

    // The demo asset rows answer 404 for an asset that is not there, and the allowed leg refuses a 404: SHIP gets two, each with a file (DemoAccessSweepRows).
    // 0001 is read by the PUT and the content GET and changed by nothing; 0009 belongs to the DELETE and the restore, which work in either order.
    [OneTimeSetUp]
    public async Task InsertDemoAssetSweepRows()
    {
        await using var connection = await OpenDatabaseAsync();
        var blobs = Host.Services.GetRequiredService<IBlobStore>();
        await new DemoAssetBuilder(SeedIds.Projects.Ship)
            .WithId(Guid.Parse("00000a55-0000-4000-8000-000000000001"))
            .WithName("Sweep clip")
            .WithFile("sweep.mp4", "video/mp4", [1, 2, 3])
            .InsertAsync(connection, blobs);
        await new DemoAssetBuilder(SeedIds.Projects.Ship)
            .WithId(Guid.Parse("00000a55-0000-4000-8000-000000000009"))
            .WithName("Sweep removed clip")
            .WithFile("sweep-removed.mp4", "video/mp4", [1, 2, 3])
            .InsertAsync(connection, blobs);
    }

    // The seed has no agent connection, and the instance rows for them need one to find (the 404 check): see AgentConnectionSweepIds.
    [OneTimeSetUp]
    public async Task InsertSweepAgentConnections()
    {
        await using var connection = await OpenDatabaseAsync();
        foreach (var id in new[] { AgentConnectionSweepIds.Live, AgentConnectionSweepIds.ToArchive })
        {
            await Dapper.SqlMapper.ExecuteAsync(connection,
                """
                INSERT INTO agent_connection (id, type, name, receiver_url, signing_secret_protected, signing_secret_last4, callback_token_hash, callback_token_last4, created_at, updated_at)
                VALUES (@id, 'linear-compatible', @name, 'https://relay.example.com/hook', 'x', 'xxxx', @hash, 'xxxx', now(), now())
                """,
                new { id, name = $"Sweep {id}", hash = id.ToByteArray() });
        }
        await Dapper.SqlMapper.ExecuteAsync(connection,
            """
            INSERT INTO agent_session (id, work_item_id, connection_id, state, repo_url, base_branch, last_activity_at, created_by, created_at, ended_at, end_reason)
            VALUES (@id, @item, @connectionId, 'completed', 'https://github.com/ShipLean/ShipLean.git', 'main', now(), @user, now(), now(), 'completed')
            """,
            new { id = AgentConnectionSweepIds.Run, item = SeedIds.WorkItems.Ship90, connectionId = AgentConnectionSweepIds.Live, user = SeedIds.Users.Joel });
        // cursor-models answers 404 for anything but a live cursor-cloud connection, so the sweep has one, with a key the fake API accepts.
        await Dapper.SqlMapper.ExecuteAsync(connection,
            """
            INSERT INTO agent_connection (id, type, name, receiver_url, signing_secret_protected, signing_secret_last4, callback_token_hash, callback_token_last4,
                                          created_at, updated_at, cursor, api_key_protected, api_key_last4)
            VALUES (@id, 'cursor-cloud', @name, 'https://api.cursor.com', @secret, 'xxxx', @hash, 'xxxx', now(), now(), @cursor::jsonb, @protected, 'last')
            """,
            new
            {
                id = AgentConnectionSweepIds.Cursor,
                name = $"Sweep {AgentConnectionSweepIds.Cursor}",
                hash = AgentConnectionSweepIds.Cursor.ToByteArray(),
                cursor = System.Text.Json.JsonSerializer.Serialize(new CursorConnectionSettings(), System.Text.Json.JsonSerializerOptions.Web),
                secret = Host.Services.GetRequiredService<AgentConnectionSecrets>().Protect(AgentConnectionSecrets.New()),
                @protected = Host.Services.GetRequiredService<CursorKeySecrets>().Protect("sweep-cursor-key-last"),
            });
    }

    // The point- and theme-keyed retro routes and the video retry route need real rows: a made-up id is a 404 whether or not access is checked.
    [OneTimeSetUp]
    public async Task InsertRetroSweepRows()
    {
        await using var connection = await OpenDatabaseAsync();
        await RetroSweepData.InsertAsync(connection);
        await VideoSweepData.InsertAsync(connection);
    }

    // The prompts use-version row needs a real version 1 on SHIP: a made-up number is a 404.
    [OneTimeSetUp]
    public async Task InsertPromptSweepRows() => await PromptSweepData.InsertAsync(ConnectionString);

    // The code comment reply and resolve rows need a real comment on their Task.
    [OneTimeSetUp]
    public async Task InsertTaskChangesSweepRows()
    {
        await using var connection = await OpenDatabaseAsync();
        await TaskChangesSweepData.InsertAsync(connection);
    }

    [TestCaseSource(typeof(SweepCalls), nameof(SweepCalls.AllRows))]
    public async Task AccessSweep_WhenAllowed_ShouldPassAccess(AccessSweepRow row)
    {
        using var response = await SweepCalls.SendAsync(Api.ActingAs(TestUser.Joel), row);

        response.StatusCode.ShouldNotBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
        ((int)response.StatusCode).ShouldBeLessThan(500);
    }
}
