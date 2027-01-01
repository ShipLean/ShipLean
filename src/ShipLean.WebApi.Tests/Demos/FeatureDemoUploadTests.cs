using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Application.Features.Demos.Upload;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.AgentDispatch;

namespace ShipLean.WebApi.Tests.Demos;

// A Feature demo's files through the real upload route and delivery, over feature_demo rows written directly, and what the page's routes do with them.
[TestFixture]
public class FeatureDemoUploadTests : ApiFixture
{
    private const string VideoName = "feature-demo.mp4";
    private const string Waiting = "Waiting for the retro analysis. The demo starts by itself once it is saved.";
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private FailingBlobStore _blobs = null!;

    protected override Action<IServiceCollection>? ConfigureTestServices => services
        => services.AddSingleton<IBlobStore>(_ => _blobs = new FailingBlobStore(new InMemoryBlobStore()));

    private sealed record Demo(
        Guid? VideoId, Guid? ScriptId, Guid? ChaptersId, decimal? Duration, DateTime? DeliveredAt, DateTime? UploadExpiresAt, string? Blocked, bool Waits,
        string YouTubeState, string? YouTubeVideoId);

    private sealed record Replaced(Guid FeatureId, Guid ItemId, string VideoId, string? Privacy, string State);

    private sealed record Live(Guid Id, string Name, string Source);

    [SetUp]
    public async Task HealBlobsAsync()
    {
        _blobs?.Heal();
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE instance_settings SET base_url = 'https://planner.example.com'");
    }

    // A Feature of a project with sprints off, asked for and waiting for its files.
    private async Task<FeatureDemoArranged> ArrangeAsync(NpgsqlConnection database, bool channel = false)
    {
        var project = await AgentDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), connection: false, repository: false);
        await database.ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @Id", new { project.Project.Id });
        if (channel)
        {
            await database.ExecuteAsync(
                """
                INSERT INTO project_youtube_channel (id, project_id, status, channel_id, channel_title, visibility, refresh_token, connected_by)
                VALUES (@id, @projectId, 'connected', 'UC-fake', 'Fake channel', 'unlisted', 'token', @user)
                """,
                new { id = Guid.NewGuid(), projectId = project.Project.Id, user = SeedIds.Users.Joel });
        }

        var feature = await FeatureDemoRows.FinishedFeatureAsync(database, project.Project.Id);
        return await FeatureDemoRows.RequestedAsync(database, feature);
    }

    // The video delivered and on YouTube, then asked for again.
    private static async Task<FeatureDemoArranged> RemakeAsync(NpgsqlConnection database, FeatureDemoArranged demo, string youTubeVideoId)
    {
        demo = await FeatureDemoRows.ReadyAsync(database, demo, deliveredAt: TimeProvider.System.GetUtcNow().AddHours(-2));
        await database.ExecuteAsync(
            "UPDATE feature_demo SET youtube_state = 'published', youtube_video_id = @youTubeVideoId, youtube_privacy = 'unlisted', youtube_attempted_at = now() WHERE feature_id = @FeatureId",
            new { youTubeVideoId, demo.FeatureId });
        return await FeatureDemoRows.RequestedAsync(database, demo);
    }

    private async Task<string> TokenAsync(FeatureDemoArranged demo)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var issued = await scope.ServiceProvider.GetRequiredService<ITransferTokens>().IssueAsync(
            new NewTransfer(TransferKind.Demo, demo.ItemId!.Value, null, VideoName, "video/mp4", SeedIds.Users.Joel, null, "Claude Code", TimeSpan.FromHours(24)));
        return issued.Token;
    }

    // listed are the keys with an entry in the features list; featureKey is the chapter's.
    private async Task<HttpResponseMessage> UploadAsync(string token, IEnumerable<string> listed, string? featureKey = null, byte[]? thumbnail = null, int thumbnails = 1)
    {
        var features = string.Join(", ", listed.Select(key => $$"""{"key": "{{key}}", "screensChanged": true, "screens": 1, "clips": 1, "pictures": 0}"""));
        var chapter = featureKey is null ? string.Empty : $", \"featureKey\": \"{featureKey}\"";
        var chapters = $$"""{"durationSeconds": 142.6, "chapters": [{"title": "Intro", "startSeconds": 0{{chapter}}}], "analytics": "read", "features": [{{features}}]}""";
        string[] order = thumbnail is null ? ["chapters", "script", "video"] : ["chapters", "script", .. Enumerable.Repeat("thumbnail", thumbnails), "video"];
        return await Client.PostAsync(
            $"api/uploads/demo?token={Uri.EscapeDataString(token)}", DemoUploadArrange.Form(chapters, "# The demo", DemoUploadArrange.Mp4(), thumbnail ?? [], order));
    }

    private async Task<DemoUploadedDto> DeliveredAsync(FeatureDemoArranged demo, string? featureKey = null, byte[]? thumbnail = null)
    {
        using var response = await UploadAsync(await TokenAsync(demo), featureKey is null ? [demo.FeatureKey] : [demo.FeatureKey, featureKey], featureKey, thumbnail);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonSerializer.Deserialize<DemoUploadedDto>(text, Wire)!;
    }

    private async Task<Demo> DemoAsync(Guid featureId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<Demo>(
            """
            SELECT video_attachment_id AS VideoId, script_attachment_id AS ScriptId, chapters_attachment_id AS ChaptersId, duration_seconds AS Duration,
                   delivered_at AS DeliveredAt, upload_expires_at AS UploadExpiresAt, blocked_message AS Blocked, waits_for_analysis AS Waits,
                   youtube_state AS YouTubeState, youtube_video_id AS YouTubeVideoId
            FROM feature_demo WHERE feature_id = @featureId
            """,
            new { featureId });
    }

    private async Task<IReadOnlyList<Replaced>> ReplacedAsync(Guid featureId)
    {
        await using var database = await OpenDatabaseAsync();
        return [.. await database.QueryAsync<Replaced>(
            "SELECT feature_id AS FeatureId, work_item_id AS ItemId, youtube_video_id AS VideoId, youtube_privacy AS Privacy, youtube_state AS State FROM feature_demo_replaced_video WHERE feature_id = @featureId",
            new { featureId })];
    }

    private async Task<IReadOnlyList<Live>> LiveAsync(Guid itemId)
    {
        await using var database = await OpenDatabaseAsync();
        return [.. await database.QueryAsync<Live>(
            "SELECT id, name, uploaded_via AS Source FROM attachment WHERE work_item_id = @itemId AND archived_at IS NULL ORDER BY name COLLATE \"C\"", new { itemId })];
    }

    private async Task<FeatureDemoDto> ReadAsync(FeatureDemoArranged demo)
    {
        using var response = await Api.ActingAs(TestUser.Joel).GetAsync(Url(demo));
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonSerializer.Deserialize<FeatureDemoDto>(text, Wire)!;
    }

    private static string Url(FeatureDemoArranged demo) => $"api/projects/{demo.ProjectId}/work-items/by-key/{demo.FeatureKey}/demo";

    [Test]
    public async Task Upload_WhenItemIsAFeatureDemo_ShouldPointTheFeatureAtTheFiles()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ArrangeAsync(database, channel: true);
        var events = Channel.CreateUnbounded<ProjectEvent>();
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(demo.ProjectId, e => events.Writer.WriteAsync(e).AsTask());

        var reply = await DeliveredAsync(demo);

        var row = await DemoAsync(demo.FeatureId);
        var files = await LiveAsync(demo.ItemId!.Value);
        files.Select(f => (f.Name, f.Source)).ShouldBe(
        [
            ("feature-demo-chapters.json", "create_feature_demo"), ("feature-demo-script.md", "create_feature_demo"), (VideoName, "create_feature_demo"),
        ]);
        (row.ChaptersId, row.ScriptId, row.VideoId).ShouldBe((files[0].Id, files[1].Id, files[2].Id));
        row.Duration.ShouldBe(142.6m);
        row.DeliveredAt.ShouldNotBeNull();
        row.UploadExpiresAt.ShouldBeNull();
        row.YouTubeState.ShouldBe("pending");
        var title = await database.ExecuteScalarAsync<string>("SELECT title FROM work_item WHERE id = @FeatureId", new { demo.FeatureId });
        var key = await database.ExecuteScalarAsync<string>("SELECT key FROM project WHERE id = @ProjectId", new { demo.ProjectId });
        (reply.SprintName, reply.FeatureKey, reply.FeatureTitle, reply.VideoAttachmentId).ShouldBe((null, demo.FeatureKey, title, files[2].Id));
        reply.OpenUrl.ShouldBe($"https://planner.example.com/p/{key}/items/{demo.FeatureKey}/demo");
        var tracked = ((RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()).Events
            .Single(e => e.Name == UsageEventNames.FeatureDemoDelivered && e.ProjectId == demo.ProjectId);
        tracked.Properties[UsageProps.Analytics].ShouldBe("read");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (await events.Reader.ReadAsync(limit.Token) is not FeatureDemoChanged changed || changed.FeatureId != demo.FeatureId)
        {
            // The store's own events.
        }

        (await ReadAsync(demo)).Status.ShouldBe(FeatureDemoStatus.Ready);
    }

    // A video lands through an older link while a newer request waits for its analysis.
    [Test]
    public async Task Upload_WhenANewerRequestWaits_ShouldNotShowItAsBlockedOverTheNewVideo()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ArrangeAsync(database);
        await FeatureDemoRows.WaitingAsync(database, demo, Waiting);

        await DeliveredAsync(demo);

        var row = await DemoAsync(demo.FeatureId);
        row.Blocked.ShouldBeNull();
        row.Waits.ShouldBeTrue();
        (await ReadAsync(demo)).Status.ShouldBe(FeatureDemoStatus.Ready);
    }

    [Test]
    public async Task Upload_WhenItIsARemake_ShouldKeepTheOldVideoUntilTheNewOneLands()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await RemakeAsync(database, await ArrangeAsync(database), "yt-old-remake");
        var old = await DemoAsync(demo.FeatureId);
        var token = await TokenAsync(demo);
        _blobs.FailOnContentType("video/mp4");

        using var failed = await UploadAsync(token, [demo.FeatureKey]);

        failed.IsSuccessStatusCode.ShouldBeFalse();
        (await DemoAsync(demo.FeatureId)).ShouldBe(old);
        (await ReplacedAsync(demo.FeatureId)).ShouldBeEmpty();
        (await LiveAsync(demo.ItemId!.Value)).Select(f => f.Id).ShouldContain(old.VideoId!.Value);

        _blobs.Heal();
        using var landed = await UploadAsync(token, [demo.FeatureKey]);

        landed.StatusCode.ShouldBe(HttpStatusCode.OK, await landed.Content.ReadAsStringAsync());
        var row = await DemoAsync(demo.FeatureId);
        row.VideoId.ShouldNotBe(old.VideoId);
        (row.YouTubeState, row.YouTubeVideoId).ShouldBe(("none", null));
        (await ReplacedAsync(demo.FeatureId)).ShouldBe([new Replaced(demo.FeatureId, demo.ItemId.Value, "yt-old-remake", "unlisted", "published")]);
        (await LiveAsync(demo.ItemId.Value)).Select(f => f.Id).ShouldNotContain(old.VideoId.Value);
    }

    [Test]
    public async Task Upload_WhenSprintsAreBackOnOrFeatureIsReopened_ShouldStillLand()
    {
        await using var database = await OpenDatabaseAsync();
        var sprintsOn = await ArrangeAsync(database);
        var reopened = await ArrangeAsync(database);
        await database.ExecuteAsync("UPDATE project SET sprints_enabled = true WHERE id = @ProjectId", new { sprintsOn.ProjectId });
        await database.ExecuteAsync(
            """
            UPDATE work_item w SET state_changed_at = now(), state_id = (
                SELECT s.id FROM state s WHERE s.project_id = w.project_id AND s.type = 'feature' AND s.category = 'inProgress' ORDER BY s.sort_order LIMIT 1)
            WHERE w.id = @FeatureId
            """,
            new { reopened.FeatureId });

        await DeliveredAsync(sprintsOn);
        await DeliveredAsync(reopened);

        (await DemoAsync(sprintsOn.FeatureId)).VideoId.ShouldNotBeNull();
        (await DemoAsync(reopened.FeatureId)).VideoId.ShouldNotBeNull();
    }

    [Test]
    public async Task Upload_WhenAFeatureMovedAwayMeanwhile_ShouldStillLand()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ArrangeAsync(database);
        var moved = await new WorkItemBuilder(demo.ProjectId).WithType("feature").WithTitle("Saved cards").WithParent(demo.FeatureId).InsertAsync(database);
        var movedKey = await database.QuerySingleAsync<string>("UPDATE work_item SET parent_id = NULL, parent_type = NULL WHERE id = @moved RETURNING key", new { moved });

        await DeliveredAsync(demo, movedKey);

        (await DemoAsync(demo.FeatureId)).VideoId.ShouldNotBeNull();
    }

    [Test]
    public async Task Upload_WhenTheDemosOwnFeatureHasNoEntry_ShouldBeRefusedShowingTheShapeAndRetryable()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ArrangeAsync(database);
        var token = await TokenAsync(demo);

        using var refused = await UploadAsync(token, []);
        using var landed = await UploadAsync(token, [demo.FeatureKey]);

        var error = await ApiClient.ReadApiErrorAsync(refused, HttpStatusCode.BadRequest);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, "chapters"));
        error.Error.ShouldStartWith($"The features list has no entry for {demo.FeatureKey}, the Feature this demo is about.");
        error.Error.ShouldContain("\"screensChanged\": true, \"screens\": 2, \"clips\": 2, \"pictures\": 0");
        landed.StatusCode.ShouldBe(HttpStatusCode.OK, await landed.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Upload_WhenTheLinkWasReplaced_ShouldBeRefusedAndKeepTheOldVideo()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await RemakeAsync(database, await ArrangeAsync(database), "yt-old-link");
        var old = await DemoAsync(demo.FeatureId);
        var token = await TokenAsync(demo);
        Host.ActAs(SeedIds.Users.Joel);
        using var scope = Host.Services.CreateScope();
        var tokens = scope.ServiceProvider.GetRequiredService<ITransferTokens>();
        var grant = (await tokens.FindAsync(TransferKind.Demo, token))!;
        await tokens.RevokeAsync(TransferKind.Demo, demo.ItemId!.Value);
        var chapters = new DemoChaptersJson(10m, [new DemoChapterJson("Intro", 0, null)]);

        // The delivery was under way when the link was replaced; a later request with the link never gets that far.
        var refused = await Should.ThrowAsync<ApiException>(() => scope.ServiceProvider.GetRequiredService<IDemoDelivery>().DeliverAsync(
            new DemoDeliveryParts(grant, token, chapters, "# Demo", new MemoryStream(DemoUploadArrange.Mp4()))));
        using var after = await UploadAsync(token, [demo.FeatureKey]);

        refused.Code.ShouldBe(ApiErrorCodes.NotFound);
        after.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DemoAsync(demo.FeatureId)).ShouldBe(old);
        (await ReplacedAsync(demo.FeatureId)).ShouldBeEmpty();
    }

    [Test]
    public async Task Upload_WhenItemIsASprintDemo_ShouldBeUnchanged()
    {
        await using var database = await OpenDatabaseAsync();
        var upload = await DemoUploadArrange.NewAsync(database, Host.Services, SeedIds.Users.Joel);

        using var response = await UploadAsync(upload.Token, []);

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        text.ShouldContain("\"sprintName\":");
        text.ShouldNotContain("featureKey");
        text.ShouldContain($"/sprints/{upload.SprintId}/demo");
        var files = await LiveAsync(upload.ItemId);
        files.Select(f => (f.Name, f.Source)).ShouldBe(
        [
            ("sprint-demo-chapters.json", "create_sprint_demo"), ("sprint-demo-script.md", "create_sprint_demo"), ("sprint-demo.mp4", "create_sprint_demo"),
        ]);
        var pointed = await database.ExecuteScalarAsync<Guid>("SELECT demo_video_attachment_id FROM sprint WHERE id = @SprintId", new { upload.SprintId });
        pointed.ShouldBe(files[2].Id);
    }

    [Test]
    public async Task Read_WhenTheVideoFileWasRemoved_ShouldShowNoDemo()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await FeatureDemoRows.ReadyAsync(database, await ArrangeAsync(database));
        await database.ExecuteAsync("UPDATE attachment SET archived_at = now() WHERE work_item_id = @ItemId AND name = @VideoName", new { demo.ItemId, VideoName });
        Host.ActAs(SeedIds.Users.Joel);
        using var scope = Host.Services.CreateScope();

        var page = await ReadAsync(demo);
        var list = await scope.ServiceProvider.GetRequiredService<IFeatureDemoStates>().FinishedAsync(demo.ProjectId, withoutDemo: true, limit: 10);

        page.Status.ShouldBe(FeatureDemoStatus.None);
        list.Rows.Select(r => r.Key).ShouldContain(demo.FeatureKey);
    }

    [Test]
    public async Task RetryYouTube_WhenItFailed_ShouldSendItAgain()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await FeatureDemoRows.ReadyAsync(database, await ArrangeAsync(database));
        await database.ExecuteAsync(
            "UPDATE feature_demo SET youtube_state = 'failed', youtube_failure = 'No quota.', youtube_warning = 'YouTube did not take it.', youtube_attempted_at = now() WHERE feature_id = @FeatureId",
            new { demo.FeatureId });

        using var response = await Api.ActingAs(TestUser.Joel).PostJsonAsync($"{Url(demo)}/youtube/retry");

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        JsonSerializer.Deserialize<FeatureDemoDto>(text, Wire)!.YouTube.State.ShouldBe(YouTubeDemoState.Pending);
        var row = await database.QuerySingleAsync<(string State, string? Failure, string? Warning, DateTime? Attempted)>(
            "SELECT youtube_state, youtube_failure, youtube_warning, youtube_attempted_at FROM feature_demo WHERE feature_id = @FeatureId", new { demo.FeatureId });
        row.ShouldBe(("pending", null, null, null));
    }

    [TestCase("pending", true)]
    [TestCase("published", true)]
    [TestCase("failed", false)]
    public async Task RetryYouTube_WhenItDidNotFail_ShouldRefuse(string state, bool hasVideo)
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await FeatureDemoRows.ReadyAsync(database, await ArrangeAsync(database));
        // attempted_at keeps the hosted publisher off the pending row.
        await database.ExecuteAsync(
            """
            UPDATE feature_demo SET youtube_state = @state, youtube_video_id = 'yt-' || feature_id, youtube_privacy = 'unlisted', youtube_attempted_at = now(),
                video_attachment_id = CASE WHEN @hasVideo THEN video_attachment_id END
            WHERE feature_id = @FeatureId
            """,
            new { state, hasVideo, demo.FeatureId });

        using var response = await Api.ActingAs(TestUser.Joel).PostJsonAsync($"{Url(demo)}/youtube/retry");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync());
        (await DemoAsync(demo.FeatureId)).YouTubeState.ShouldBe(state);
    }

    private async Task<(Guid? ThumbnailId, string? Warning)> ThumbnailAsync(Guid featureId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<(Guid?, string?)>(
            "SELECT thumbnail_attachment_id, youtube_warning FROM feature_demo WHERE feature_id = @featureId", new { featureId });
    }

    [Test]
    public async Task Upload_WhenItHasAThumbnail_ShouldStoreItAndPointTheFeatureAtIt()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ArrangeAsync(database);

        await DeliveredAsync(demo, thumbnail: DemoUploadArrange.PngOfSize(64));

        var stored = (await LiveAsync(demo.ItemId!.Value)).Single(f => f.Name == "feature-demo-thumbnail.png");
        (await ThumbnailAsync(demo.FeatureId)).ThumbnailId.ShouldBe(stored.Id);
    }

    [Test]
    public async Task Upload_WhenARemakeHasNoThumbnail_ShouldClearTheOldOneAndItsWarning()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ArrangeAsync(database);
        await DeliveredAsync(demo, thumbnail: DemoUploadArrange.PngOfSize(64));
        await database.ExecuteAsync("UPDATE feature_demo SET youtube_warning = 'YouTube did not take it.' WHERE feature_id = @FeatureId", new { demo.FeatureId });

        await DeliveredAsync(demo);

        (await ThumbnailAsync(demo.FeatureId)).ShouldBe((null, null));
        (await LiveAsync(demo.ItemId!.Value)).Select(f => f.Name).ShouldBe(["feature-demo-chapters.json", "feature-demo-script.md", VideoName]);
    }

    [Test]
    public async Task Upload_WhenTheDemosOwnFeatureWasRemoved_ShouldStillLand()
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ArrangeAsync(database);
        await database.ExecuteAsync(
            """
            UPDATE work_item w SET state_changed_at = now(), state_id = (
                SELECT s.id FROM state s WHERE s.project_id = w.project_id AND s.type = 'feature' AND s.category = 'removed' LIMIT 1)
            WHERE w.id = @FeatureId
            """,
            new { demo.FeatureId });

        await DeliveredAsync(demo);

        (await DemoAsync(demo.FeatureId)).VideoId.ShouldNotBeNull();
    }

    [TestCase(1, 0, "thumbnail", "The thumbnail must be a PNG or a JPEG.")]
    [TestCase(2, 64, "video", "Expected the video part next but found thumbnail:")]
    public async Task Upload_WhenTheThumbnailIsEmptyOrSentTwice_ShouldBeRefusedAndRetryable(int count, int size, string field, string message)
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ArrangeAsync(database);
        var token = await TokenAsync(demo);
        var image = size == 0 ? [] : DemoUploadArrange.PngOfSize(size);

        using var refused = await UploadAsync(token, [demo.FeatureKey], thumbnail: image, thumbnails: count);

        var error = await ApiClient.ReadApiErrorAsync(refused, HttpStatusCode.BadRequest);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.Validation, field));
        error.Error.ShouldStartWith(message);
        (await DemoAsync(demo.FeatureId)).VideoId.ShouldBeNull();
        using var landed = await UploadAsync(token, [demo.FeatureKey]);
        landed.StatusCode.ShouldBe(HttpStatusCode.OK, await landed.Content.ReadAsStringAsync());
    }
}
