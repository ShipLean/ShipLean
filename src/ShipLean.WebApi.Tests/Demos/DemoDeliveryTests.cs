using System.Text;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Application.Features.Demos.Upload;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Application.Storage;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport.Identity;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Demos;

// K8's delivery over the real attachment store, blob store and database. A good set is delivered first in each failure test, so there is an old set to keep.
[TestFixture]
public class DemoDeliveryTests : ApiFixture
{
    private FailingBlobStore _blobs = null!;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        var real = services.Single(d => d.ServiceType == typeof(IBlobStore));
        services.Remove(real);
        services.AddSingleton<IBlobStore>(sp => _blobs = new FailingBlobStore((IBlobStore)real.ImplementationFactory!(sp)));
    };

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private IReadOnlyList<UsageEvent> DeliveredEvents(Guid projectId)
        => [.. Usage.Events.Where(e => e.Name == UsageEventNames.SprintDemoDelivered && e.ProjectId == projectId)];

    [SetUp]
    public void HealBlobs() => _blobs?.Heal();

    private sealed record Arranged(Guid ProjectId, Guid SprintId, Guid ItemId);

    private sealed record Pointers(Guid? VideoId, Guid? ScriptId, Guid? ChaptersId, decimal? DurationSeconds, string YouTubeState);

    private sealed record Replaced(
        Guid SprintId, Guid ItemId, string VideoId, string? Privacy, string State, DateTimeOffset PublishedAt,
        DateTimeOffset? DeletedAt, Guid? DeletedBy, string? DeletedAgent);

    private static readonly DateTimeOffset OldPublishedAt = new(2026, 3, 4, 10, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset OldDeletedAt = new(2026, 3, 5, 8, 0, 0, TimeSpan.Zero);

    private async Task<Arranged> ArrangeAsync()
    {
        await using var database = await OpenDatabaseAsync();
        using var scope = Host.Services.CreateScope();
        var (projectId, sprintId, itemId) = await DemoRunArrange.NewDemoAsync(database, Api, scope.ServiceProvider.GetRequiredService<IDemoRunStarter>());
        _ = Host.Services.GetRequiredService<IBlobStore>();
        return new Arranged(projectId, sprintId, itemId);
    }

    private static DemoChaptersJson Chapters(decimal duration = 142.6m)
        => new(duration, [new DemoChapterJson("Intro", 0, null), new DemoChapterJson("Checkout", 15.2m, null)]);

    private async Task<string> TokenAsync(Arranged demo, bool claim = false)
    {
        using var scope = Host.Services.CreateScope();
        var tokens = scope.ServiceProvider.GetRequiredService<ITransferTokens>();
        var issued = await tokens.IssueAsync(new NewTransfer(TransferKind.Demo, demo.ItemId, null, "sprint-demo.mp4", "video/mp4", SeedIds.Users.Joel, null, "Claude Code", TimeSpan.FromHours(24)));
        if (claim)
        {
            (await tokens.ClaimAsync(issued.Token)).ShouldBeTrue();
        }

        return issued.Token;
    }

    private async Task<DemoUploadedDto> DeliverAsync(
        Arranged demo, string script = "# Demo", int videoBytes = 300, byte fill = 1, AttachmentLimits? limits = null, string? token = null, DemoChaptersJson? chapters = null,
        DemoThumbnail? thumbnail = null)
    {
        using var scope = Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        token ??= await TokenAsync(demo);
        var grant = await services.GetRequiredService<ITransferTokens>().FindAsync(TransferKind.Demo, token)
            ?? new TransferGrant(TransferKind.Demo, demo.ItemId, null, "sprint-demo.mp4", "video/mp4", SeedIds.Users.Joel, "Claude Code", TestDates.FarFuture, null);
        var effective = limits ?? services.GetRequiredService<AttachmentLimits>();
        var store = new AttachmentStore(
            services.GetRequiredService<NpgsqlDataSource>(), services.GetRequiredService<ICurrentUser>(), services.GetRequiredService<IBlobStore>(),
            TimeProvider.System, services.GetRequiredService<IProjectEvents>(), effective, new FixedViewerZone());
        var delivery = new DemoDelivery(
            store, services.GetRequiredService<ITransferTokens>(), services.GetRequiredService<IProjectEvents>(), effective,
            services.GetRequiredService<IUsageEvents>(), TimeProvider.System, services.GetRequiredService<NpgsqlDataSource>());
        return await delivery.DeliverAsync(
            new DemoDeliveryParts(grant, token, chapters ?? Chapters(), script, new MemoryStream(Enumerable.Repeat(fill, videoBytes).ToArray()), thumbnail), CancellationToken.None);
    }

    private async Task<Pointers> PointersAsync(Guid sprintId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<Pointers>(
            "SELECT demo_video_attachment_id AS VideoId, demo_script_attachment_id AS ScriptId, demo_chapters_attachment_id AS ChaptersId, demo_duration_seconds AS DurationSeconds, demo_youtube_state AS YouTubeState FROM sprint WHERE id = @sprintId",
            new { sprintId });
    }

    private async Task<IReadOnlyList<Replaced>> ReplacedAsync(Guid sprintId)
    {
        await using var database = await OpenDatabaseAsync();
        return [.. await database.QueryAsync<Replaced>(
            """
            SELECT sprint_id AS SprintId, work_item_id AS ItemId, youtube_video_id AS VideoId, youtube_privacy AS Privacy, youtube_state AS State,
                   published_at AS PublishedAt, youtube_deleted_at AS DeletedAt, youtube_deleted_by AS DeletedBy, youtube_deleted_agent AS DeletedAgent
            FROM sprint_demo_replaced_video WHERE sprint_id = @sprintId
            """,
            new { sprintId })];
    }

    private async Task<IReadOnlyList<AttachmentDto>> LiveAsync(Guid itemId)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().ListAsync(itemId);
    }

    private async Task<byte[]> BytesAsync(Guid attachmentId)
    {
        using var scope = Host.Services.CreateScope();
        var (_, content) = await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().OpenAsync(attachmentId);
        await using var stream = content.Content;
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        return copy.ToArray();
    }

    private async Task AssertOldSetLiveAsync(Arranged demo, DemoUploadedDto old, Pointers oldPointers, int expectedLive = 3)
    {
        (await PointersAsync(demo.SprintId)).ShouldBe(oldPointers);
        var live = await LiveAsync(demo.ItemId);
        live.Count.ShouldBe(expectedLive);
        live.Select(a => a.Id).ShouldContain(oldPointers.VideoId!.Value);
        live.Select(a => a.Id).ShouldContain(oldPointers.ScriptId!.Value);
        live.Select(a => a.Id).ShouldContain(oldPointers.ChaptersId!.Value);
        (await BytesAsync(old.VideoAttachmentId)).ShouldBe(Enumerable.Repeat((byte)1, 300).ToArray());
    }

    [Test]
    public async Task Deliver_WhenValid_ShouldStoreThreeFilesAndMoveThePointers()
    {
        var demo = await ArrangeAsync();

        var uploaded = await DeliverAsync(demo, "# The demo\n\nShip it.", videoBytes: 4096, fill: 7);

        var pointers = await PointersAsync(demo.SprintId);
        pointers.VideoId.ShouldBe(uploaded.VideoAttachmentId);
        pointers.DurationSeconds.ShouldBe(142.60m);
        var live = (await LiveAsync(demo.ItemId)).ToDictionary(a => a.Name);
        live.Keys.OrderBy(n => n).ShouldBe(["sprint-demo-chapters.json", "sprint-demo-script.md", "sprint-demo.mp4"]);
        live["sprint-demo.mp4"].Id.ShouldBe(pointers.VideoId!.Value);
        live["sprint-demo-script.md"].Id.ShouldBe(pointers.ScriptId!.Value);
        live["sprint-demo-chapters.json"].Id.ShouldBe(pointers.ChaptersId!.Value);
        live["sprint-demo.mp4"].ContentType.ShouldBe("video/mp4");
        (await BytesAsync(pointers.VideoId.Value)).ShouldBe(Enumerable.Repeat((byte)7, 4096).ToArray());
        Encoding.UTF8.GetString(await BytesAsync(pointers.ScriptId.Value)).ShouldBe("# The demo\n\nShip it.");
        Encoding.UTF8.GetString(await BytesAsync(pointers.ChaptersId.Value)).ShouldContain("\"Checkout\"");
        uploaded.VideoBytes.ShouldBe(4096);
        uploaded.Chapters.ShouldBe(2);
        uploaded.OpenUrl.ShouldEndWith($"/sprints/{demo.SprintId}/demo");
        await using var database = await OpenDatabaseAsync();
        (await database.ExecuteScalarAsync<DateTimeOffset?>("SELECT demo_delivered_at FROM sprint WHERE id = @id", new { id = demo.SprintId })).ShouldNotBeNull();
    }

    [Test]
    public async Task Deliver_WhenChaptersPartFails_ShouldLeaveOldFilesAndPointersLive()
    {
        (await FailPartAsync("application/json")).ShouldBe("The blob store failed on application/json.");
    }

    [Test]
    public async Task Deliver_WhenScriptPartFails_ShouldLeaveOldFilesAndPointersLive()
    {
        (await FailPartAsync("text/markdown")).ShouldBe("The blob store failed on text/markdown.");
    }

    [Test]
    public async Task Deliver_WhenVideoPartFails_ShouldLeaveOldFilesAndPointersLive()
    {
        (await FailPartAsync("video/mp4")).ShouldBe("The blob store failed on video/mp4.");
    }

    // The part is named by its content type (chapters application/json, script text/markdown, video video/mp4), so the order of the puts doesn't matter.
    private async Task<string> FailPartAsync(string contentType)
    {
        var demo = await ArrangeAsync();
        var old = await DeliverAsync(demo);
        var oldPointers = await PointersAsync(demo.SprintId);
        _blobs.FailOnContentType(contentType);

        var failure = await Should.ThrowAsync<IOException>(async () => await DeliverAsync(demo, "# Newer", videoBytes: 500, fill: 9));

        await AssertOldSetLiveAsync(demo, old, oldPointers);
        return failure.Message;
    }

    [Test]
    public async Task Deliver_WhenPointerWriteFails_ShouldLeaveOldFilesAndPointersLive()
    {
        var demo = await ArrangeAsync();
        var old = await DeliverAsync(demo);
        var oldPointers = await PointersAsync(demo.SprintId);
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE sprint SET demo_work_item_id = NULL WHERE id = @id", new { id = demo.SprintId });
        }

        await Should.ThrowAsync<InvalidOperationException>(async () => await DeliverAsync(demo, "# Newer", videoBytes: 500, fill: 9));

        await AssertOldSetLiveAsync(demo, old, oldPointers);
    }

    [Test]
    public async Task Deliver_WhenRevokedAfterClaim_ShouldRollBackAndLeaveTheNewRunsPointers()
    {
        var demo = await ArrangeAsync();
        var old = await DeliverAsync(demo);
        var oldPointers = await PointersAsync(demo.SprintId);
        var stale = await TokenAsync(demo, claim: true);
        using (var scope = Host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ITransferTokens>().RevokeAsync(TransferKind.Demo, demo.ItemId);
        }

        var refused = await Should.ThrowAsync<ApiException>(async () => await DeliverAsync(demo, "# Stale", videoBytes: 500, fill: 9, token: stale));

        refused.Code.ShouldBe(ApiErrorCodes.NotFound);
        refused.Message.ShouldBe("That upload link is not valid.");
        await AssertOldSetLiveAsync(demo, old, oldPointers);
    }

    [Test]
    public async Task Deliver_WhenVideoOverDemoLimit_ShouldBeValidationAndChangeNothing()
    {
        var demo = await ArrangeAsync();
        var old = await DeliverAsync(demo);
        var oldPointers = await PointersAsync(demo.SprintId);

        var refused = await Should.ThrowAsync<ApiException>(async () => await DeliverAsync(demo, videoBytes: 2000, limits: new AttachmentLimits(10_000, 100_000, 1000)));

        refused.Code.ShouldBe(ApiErrorCodes.Validation);

        await AssertOldSetLiveAsync(demo, old, oldPointers);
    }

    [Test]
    public async Task Deliver_WhenVideoOverOldFileLimitButUnderDemoLimit_ShouldStore()
    {
        var demo = await ArrangeAsync();

        var uploaded = await DeliverAsync(demo, videoBytes: 3000, limits: new AttachmentLimits(1000, 100_000, 5000));

        uploaded.VideoBytes.ShouldBe(3000);
        (await PointersAsync(demo.SprintId)).VideoId.ShouldBe(uploaded.VideoAttachmentId);
    }

    [Test]
    public async Task Deliver_WhenRetried_ShouldReplaceAndCountOnlyTheNewFiles()
    {
        var demo = await ArrangeAsync();
        var limits = new AttachmentLimits(10_000, 7000, 5000);
        var first = await DeliverAsync(demo, videoBytes: 3500, limits: limits);

        var second = await DeliverAsync(demo, videoBytes: 3500, fill: 2, limits: limits);

        second.VideoAttachmentId.ShouldNotBe(first.VideoAttachmentId);
        var live = await LiveAsync(demo.ItemId);
        live.Count.ShouldBe(3);
        live.ShouldNotContain(a => a.Id == first.VideoAttachmentId);
        (await PointersAsync(demo.SprintId)).VideoId.ShouldBe(second.VideoAttachmentId);
        (await BytesAsync(second.VideoAttachmentId))[0].ShouldBe((byte)2);
    }

    [Test]
    public async Task Deliver_WhenOverTheItemTotal_ShouldBeValidationAndChangeNothing()
    {
        var demo = await ArrangeAsync();
        var old = await DeliverAsync(demo);
        var oldPointers = await PointersAsync(demo.SprintId);
        using (var scope = Host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().AddAsync(demo.ItemId, "other.bin", "application/octet-stream", new MemoryStream(new byte[5000]));
        }

        var refused = await Should.ThrowAsync<ApiException>(async () => await DeliverAsync(demo, videoBytes: 3500, fill: 9, limits: new AttachmentLimits(10_000, 7000, 5000)));

        refused.Code.ShouldBe(ApiErrorCodes.Validation);
        await AssertOldSetLiveAsync(demo, old, oldPointers, expectedLive: 4);
    }

    [Test]
    public async Task Deliver_WhenChannelConnected_ShouldSetYouTubePending()
    {
        var demo = await ArrangeAsync();
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync(
                "INSERT INTO project_youtube_channel (id, project_id, status, channel_id, channel_title, refresh_token, connected_by) VALUES (@id, @projectId, 'connected', 'UC1', 'Channel', 'x', @user)",
                new { id = Guid.NewGuid(), projectId = demo.ProjectId, user = SeedIds.Users.Joel });
        }

        await DeliverAsync(demo);

        (await PointersAsync(demo.SprintId)).YouTubeState.ShouldBe("pending");
    }

    [Test]
    public async Task Deliver_WhenNoChannel_ShouldSetYouTubeNone()
    {
        var demo = await ArrangeAsync();

        await DeliverAsync(demo);

        (await PointersAsync(demo.SprintId)).YouTubeState.ShouldBe("none");
    }

    [Test]
    public async Task Deliver_ShouldClearTheOldYouTubeResult()
    {
        var demo = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            """
            UPDATE sprint SET demo_youtube_state = 'failed', demo_youtube_video_id = 'abc', demo_youtube_privacy = 'unlisted',
                demo_youtube_failure = 'Quota', demo_youtube_attempted_at = now() WHERE id = @id
            """, new { id = demo.SprintId });

        await DeliverAsync(demo);

        var row = await database.QuerySingleAsync<(string State, string? VideoId, string? Privacy, string? Failure, DateTimeOffset? Attempted)>(
            "SELECT demo_youtube_state, demo_youtube_video_id, demo_youtube_privacy, demo_youtube_failure, demo_youtube_attempted_at FROM sprint WHERE id = @id", new { id = demo.SprintId });
        row.ShouldBe(("none", null, null, null, null));
    }

    [Test]
    public async Task Deliver_WhenTheOldDemoIsOnYouTube_ShouldKeepItsVideoAsReplaced()
    {
        var demo = await ArrangeAsync();
        var videoId = $"old-{demo.SprintId:N}";
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            """
            UPDATE sprint SET demo_youtube_state = 'published', demo_youtube_video_id = @videoId, demo_youtube_privacy = 'public',
                demo_youtube_attempted_at = @OldPublishedAt WHERE id = @id
            """, new { id = demo.SprintId, videoId, OldPublishedAt });

        await DeliverAsync(demo);

        (await ReplacedAsync(demo.SprintId)).ShouldBe([new Replaced(demo.SprintId, demo.ItemId, videoId, "public", "published", OldPublishedAt, null, null, null)]);
    }

    [Test]
    public async Task Deliver_WhenTheOldDemoWasDeletedFromYouTube_ShouldKeepWhoDeletedIt()
    {
        var demo = await ArrangeAsync();
        var videoId = $"gone-{demo.SprintId:N}";
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            """
            UPDATE sprint SET demo_youtube_state = 'deleted', demo_youtube_video_id = @videoId, demo_youtube_privacy = 'private',
                demo_youtube_attempted_at = @OldPublishedAt, demo_youtube_deleted_at = @OldDeletedAt, demo_youtube_deleted_by = @user,
                demo_youtube_deleted_agent = 'Claude Code' WHERE id = @id
            """, new { id = demo.SprintId, videoId, OldPublishedAt, OldDeletedAt, user = SeedIds.Users.Priya });

        await DeliverAsync(demo);

        (await ReplacedAsync(demo.SprintId)).ShouldBe(
            [new Replaced(demo.SprintId, demo.ItemId, videoId, "private", "deleted", OldPublishedAt, OldDeletedAt, SeedIds.Users.Priya, "Claude Code")]);
        (await database.ExecuteScalarAsync<bool>(
            "SELECT demo_youtube_deleted_at IS NULL AND demo_youtube_deleted_by IS NULL AND demo_youtube_deleted_agent IS NULL FROM sprint WHERE id = @id",
            new { id = demo.SprintId })).ShouldBeTrue();
    }

    // A delete holds the sprint row while the delivery runs, so the copy has to wait for it and take what it committed.
    [Test]
    public async Task Deliver_WhenTheDemoIsBeingDeletedFromYouTube_ShouldWaitAndKeepTheDeletion()
    {
        var demo = await ArrangeAsync();
        var videoId = $"racing-{demo.SprintId:N}";
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            """
            UPDATE sprint SET demo_youtube_state = 'published', demo_youtube_video_id = @videoId, demo_youtube_privacy = 'public',
                demo_youtube_attempted_at = @OldPublishedAt WHERE id = @id
            """, new { id = demo.SprintId, videoId, OldPublishedAt });
        await using var deleting = await OpenDatabaseAsync();
        await using var deletion = await deleting.BeginTransactionAsync();
        await deleting.ExecuteAsync(
            """
            UPDATE sprint SET demo_youtube_state = 'deleted', demo_youtube_deleted_at = @OldDeletedAt, demo_youtube_deleted_by = @user,
                demo_youtube_deleted_agent = 'Claude Code' WHERE id = @id
            """, new { id = demo.SprintId, OldDeletedAt, user = SeedIds.Users.Priya }, deletion);

        var delivering = DeliverAsync(demo);
        await WaitUntilBlockedByAsync(database, deleting.ProcessID, delivering);
        await deletion.CommitAsync();
        await delivering;

        (await ReplacedAsync(demo.SprintId)).ShouldBe(
            [new Replaced(demo.SprintId, demo.ItemId, videoId, "public", "deleted", OldPublishedAt, OldDeletedAt, SeedIds.Users.Priya, "Claude Code")]);
    }

    // Returns once some backend waits on a lock the holder has. Throws if the work finishes without waiting, or after the limit.
    private static async Task WaitUntilBlockedByAsync(NpgsqlConnection observer, int holder, Task work)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var blocked = new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE datname = current_database() AND @holder = ANY(pg_blocking_pids(pid)))",
            new { holder }, cancellationToken: limit.Token);
        while (!await observer.ExecuteScalarAsync<bool>(blocked))
        {
            if (work.IsCompleted)
            {
                await work;
                throw new InvalidOperationException("The work finished without waiting on the holder's lock.");
            }
        }
    }

    [TestCase("none", null)]
    [TestCase("pending", null)]
    [TestCase("failed", "half-sent")]
    public async Task Deliver_WhenTheOldDemoNeverReachedYouTube_ShouldKeepNothing(string state, string? videoId)
    {
        var demo = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync(
            "UPDATE sprint SET demo_youtube_state = @state, demo_youtube_video_id = @videoId, demo_youtube_attempted_at = now() WHERE id = @id",
            new { id = demo.SprintId, state, videoId });

        await DeliverAsync(demo);

        (await ReplacedAsync(demo.SprintId)).ShouldBeEmpty();
    }

    [Test]
    public async Task Deliver_ShouldPublishSprintDemoChangedAfterTheCommit()
    {
        var demo = await ArrangeAsync();
        var events = new RecordedDemoDeliveryEvents(Host.Services.GetRequiredService<NpgsqlDataSource>());
        using var scope = Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<IAttachmentStore>();
        var token = await TokenAsync(demo);
        var grant = (await services.GetRequiredService<ITransferTokens>().FindAsync(TransferKind.Demo, token))!;

        var uploaded = await new DemoDelivery(
                store, services.GetRequiredService<ITransferTokens>(), events, services.GetRequiredService<AttachmentLimits>(),
                services.GetRequiredService<IUsageEvents>(), TimeProvider.System, services.GetRequiredService<NpgsqlDataSource>())
            .DeliverAsync(new DemoDeliveryParts(grant, token, Chapters(), "# Demo", new MemoryStream(new byte[100])), CancellationToken.None);

        events.Published.ShouldBe([new SprintDemoChanged(demo.ProjectId, demo.SprintId)]);
        events.VideoPointerAtPublish.ShouldBe(uploaded.VideoAttachmentId);
    }

    [TestCase("read", "read")]
    [TestCase("unreachable", "unreachable")]
    [TestCase("notSetUp", "notSetUp")]
    [TestCase(null, "notReported")]
    public async Task Deliver_WhenCommitted_ShouldTrackDeliveredWithTheAnalyticsValue(string? inFile, string tracked)
    {
        var demo = await ArrangeAsync();

        await DeliverAsync(demo, chapters: Chapters() with { Analytics = inFile });

        var delivered = DeliveredEvents(demo.ProjectId).ShouldHaveSingleItem();
        delivered.Surface.ShouldBe(UsageSurface.System);
        delivered.Actor.ShouldBe(UsageActor.System);
        delivered.ProjectCount.ShouldBe(1);
        delivered.Outcome.ShouldBe(UsageOutcome.Ok);
        delivered.Source.ShouldBe("system:DemoDelivery");
        delivered.Properties.ShouldHaveSingleItem().ShouldBe(new KeyValuePair<string, object>("analytics", tracked));
    }

    [Test]
    public async Task Deliver_WhenTheLinkWasRevoked_ShouldTrackNothing()
    {
        var demo = await ArrangeAsync();
        var stale = await TokenAsync(demo, claim: true);
        using (var scope = Host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ITransferTokens>().RevokeAsync(TransferKind.Demo, demo.ItemId);
        }

        await Should.ThrowAsync<ApiException>(async () => await DeliverAsync(demo, token: stale));

        DeliveredEvents(demo.ProjectId).ShouldBeEmpty();
    }

    [Test]
    public async Task Deliver_ShouldStampTheAttachmentsWithTheAgent()
    {
        var demo = await ArrangeAsync();

        await DeliverAsync(demo);

        var live = await LiveAsync(demo.ItemId);
        live.Count.ShouldBe(3);
        live.ShouldAllBe(a => a.AgentName == "Claude Code" && a.Via == "create_sprint_demo");
    }

    private async Task<(Guid? ThumbnailId, string? Warning)> ThumbnailAsync(Guid sprintId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<(Guid?, string?)>(
            "SELECT demo_thumbnail_attachment_id, demo_youtube_warning FROM sprint WHERE id = @sprintId", new { sprintId });
    }

    [TestCase("image/png", "sprint-demo-thumbnail.png")]
    [TestCase("image/jpeg", "sprint-demo-thumbnail.jpg")]
    public async Task Deliver_WhenItHasAThumbnail_ShouldStoreItAndPointTheSprintAtIt(string contentType, string name)
    {
        var demo = await ArrangeAsync();
        byte[] image = [4, 5, 6];

        await DeliverAsync(demo, thumbnail: new DemoThumbnail(contentType, image));

        var (thumbnailId, _) = await ThumbnailAsync(demo.SprintId);
        var stored = (await LiveAsync(demo.ItemId)).Single(a => a.Name == name);
        (stored.Id, stored.ContentType).ShouldBe((thumbnailId!.Value, contentType));
        (await BytesAsync(stored.Id)).ShouldBe(image);
    }

    [Test]
    public async Task Deliver_WhenARemakeHasNoThumbnail_ShouldClearTheOldOneAndItsWarning()
    {
        var demo = await ArrangeAsync();
        await DeliverAsync(demo, thumbnail: new DemoThumbnail("image/png", new byte[] { 4 }));
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE sprint SET demo_youtube_warning = 'YouTube did not take it.' WHERE id = @SprintId", new { demo.SprintId });

        await DeliverAsync(demo);

        (await ThumbnailAsync(demo.SprintId)).ShouldBe((null, null));
        (await LiveAsync(demo.ItemId)).Select(a => a.Name).Order().ShouldBe(["sprint-demo-chapters.json", "sprint-demo-script.md", "sprint-demo.mp4"]);
    }

    [Test]
    public async Task Deliver_WhenARemakesThumbnailIsTheOtherImageType_ShouldKeepOnlyTheNewOne()
    {
        var demo = await ArrangeAsync();
        await DeliverAsync(demo, thumbnail: new DemoThumbnail("image/png", new byte[] { 4 }));

        await DeliverAsync(demo, thumbnail: new DemoThumbnail("image/jpeg", new byte[] { 5 }));

        var kept = (await LiveAsync(demo.ItemId)).Where(a => a.Name.Contains("thumbnail", StringComparison.Ordinal)).ToList();
        kept.Select(a => a.Name).ShouldBe(["sprint-demo-thumbnail.jpg"]);
        (await ThumbnailAsync(demo.SprintId)).ThumbnailId.ShouldBe(kept[0].Id);
    }

    [Test]
    public async Task Deliver_WhenTheThumbnailCantBeStored_ShouldLeaveOldFilesAndPointersLive()
    {
        var demo = await ArrangeAsync();
        var old = await DeliverAsync(demo, thumbnail: new DemoThumbnail("image/png", new byte[] { 4 }));
        var oldPointers = await PointersAsync(demo.SprintId);
        var oldThumbnail = await ThumbnailAsync(demo.SprintId);
        _blobs.FailOnContentType("image/png");

        await Should.ThrowAsync<IOException>(() => DeliverAsync(demo, fill: 2, thumbnail: new DemoThumbnail("image/png", new byte[] { 5 })));

        await AssertOldSetLiveAsync(demo, old, oldPointers, expectedLive: 4);
        (await ThumbnailAsync(demo.SprintId)).ShouldBe(oldThumbnail);
    }
}
