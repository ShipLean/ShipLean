using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Fakes.YouTube;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Application.Features.Demos.YouTube;
using ShipLean.Application.Integrations;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Logging;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.AgentDispatch;

namespace ShipLean.WebApi.Tests.Demos;

// K12's forward over the real database, attachment store, Data Protection and route, with the fake client behind IYouTubeClient. PublishDueAsync is
// called directly. It shows what the publisher does when YouTube answers as the fake is told to; it does not show that Google answers so.
[TestFixture]
public class YouTubePublishTests : ApiFixture
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };
    private IYouTubeClient _client = new FakeYouTubeClient();
    private readonly FixedYouTubeSettings _settings = new();
    private readonly RecordedLogs _logs = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IYouTubeClient>();
        services.AddScoped<IYouTubeClient>(_ => _client);
        services.RemoveAll<IYouTubeSettings>();
        services.AddSingleton<IYouTubeSettings>(_settings);
        services.RemoveAll<ILoggerFactory>();
        services.AddSingleton<ILoggerFactory>(_logs);
    };

    private FakeYouTubeClient Fake => _client switch
    {
        FaultingYouTubeClient faulting => faulting.Inner,
        GatedYouTubeClient gated => gated.Inner,
        _ => (FakeYouTubeClient)_client,
    };

    private sealed record Arranged(Guid ProjectId, string ProjectName, Guid SprintId, Guid ItemId, Guid VideoId, Guid ChaptersId, byte[] Video);

    private sealed record Stored(string State, string? VideoId, string? Privacy, string? Failure, DateTimeOffset? AttemptedAt);

    [SetUp]
    public async Task Reset()
    {
        _client = new FakeYouTubeClient();
        _settings.Client = new YouTubeClientSettings("client-id", "client-secret");
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE sprint SET demo_youtube_state = 'none' WHERE demo_youtube_state = 'pending'");
        await database.ExecuteAsync("UPDATE feature_demo SET youtube_state = 'none' WHERE youtube_state = 'pending'");
    }

    private DemoYouTubePublisher Publisher() => ActivatorUtilities.CreateInstance<DemoYouTubePublisher>(Host.Services);

    private static string Chapters(params (string Title, decimal Start)[] chapters)
        => JsonSerializer.Serialize(new DemoChaptersJson(4000m, [.. chapters.Select(c => new DemoChapterJson(c.Title, c.Start, null))]), Wire);

    private async Task<Guid> AddFileAsync(Guid itemId, string name, string contentType, byte[] bytes)
    {
        using var scope = Host.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().AddAsync(itemId, name, contentType, new MemoryStream(bytes))).Id;
    }

    // A project with a connected channel (visibility given; none for no channel row), a demo item holding the three files, and the sprint pending a forward.
    private async Task<Arranged> ArrangeAsync(
        string? channelVisibility = "unlisted", string state = "pending", string? chapters = null, string? failure = null, bool disconnected = false)
    {
        await using var database = await OpenDatabaseAsync();
        var project = await AgentDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel), connection: false, repository: false);
        var sprintId = await DemoRunArrange.NewSprintAsync(database, project.Project.Id);
        using var scope = Host.Services.CreateScope();
        var itemId = await scope.ServiceProvider.GetRequiredService<IDemoRunStarter>().GetOrCreateItemAsync(project.Project.Id, sprintId, "Sprint 23", CancellationToken.None);

        var video = new byte[4096];
        Random.Shared.NextBytes(video);
        var videoId = await AddFileAsync(itemId, "sprint-demo.mp4", "video/mp4", video);
        var chaptersId = await AddFileAsync(itemId, "sprint-demo-chapters.json", "application/json", Encoding.UTF8.GetBytes(chapters ?? Chapters(("Intro", 0m), ("Search", 75.9m))));
        await database.ExecuteAsync(
            """
            UPDATE sprint SET demo_video_attachment_id = @videoId, demo_chapters_attachment_id = @chaptersId, demo_duration_seconds = 4000, demo_delivered_at = now(),
                              demo_youtube_state = @state, demo_youtube_failure = @failure WHERE id = @sprintId
            """,
            new { videoId, chaptersId, state, failure, sprintId });

        if (channelVisibility is not null)
        {
            // The refresh token is one the fake issued, stored as the connect step stores it, so the publisher has to open it.
            var issued = await Fake.ExchangeCodeAsync(_settings.Client!, "code", "https://x.test/cb", CancellationToken.None);
            var stored = disconnected ? string.Empty : Host.Services.GetRequiredService<IntegrationTokens>().Protect(issued.RefreshToken);
            await database.ExecuteAsync(
                """
                INSERT INTO project_youtube_channel (id, project_id, status, channel_id, channel_title, visibility, refresh_token, connected_by, archived_at)
                VALUES (@id, @projectId, 'connected', 'UC-fake-channel', 'Fake channel', @channelVisibility, @stored, @user, CASE WHEN @disconnected THEN now() END)
                """,
                new { id = Guid.NewGuid(), projectId = project.Project.Id, channelVisibility, stored, user = SeedIds.Users.Joel, disconnected });
        }

        var name = await database.ExecuteScalarAsync<string>("SELECT name FROM project WHERE id = @id", new { id = project.Project.Id });
        return new Arranged(project.Project.Id, name!, sprintId, itemId, videoId, chaptersId, video);
    }

    private async Task<Stored> StoredAsync(Guid sprintId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<Stored>(
            """
            SELECT demo_youtube_state AS State, demo_youtube_video_id AS VideoId, demo_youtube_privacy AS Privacy, demo_youtube_failure AS Failure,
                   demo_youtube_attempted_at AS AttemptedAt FROM sprint WHERE id = @sprintId
            """,
            new { sprintId });
    }

    private async Task<bool> LiveAsync(Guid attachmentId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<bool>("SELECT archived_at IS NULL FROM attachment WHERE id = @attachmentId", new { attachmentId });
    }

    private async Task<SprintDemoPointers> PointersAsync(Guid sprintId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<SprintDemoPointers>(
            "SELECT demo_video_attachment_id AS VideoPointer, demo_chapters_attachment_id AS ChaptersPointer, demo_work_item_id AS ItemPointer FROM sprint WHERE id = @sprintId", new { sprintId });
    }

    private sealed record SprintDemoPointers(Guid? VideoPointer, Guid? ChaptersPointer, Guid? ItemPointer);

    [Test]
    public async Task Publish_WhenPending_ShouldUploadKeptFileAtChannelVisibilityAndRecordIt()
    {
        var demo = await ArrangeAsync("unlisted");

        var published = await Publisher().PublishDueAsync();

        published.ShouldBeGreaterThanOrEqualTo(1);
        var sent = Fake.Uploads.Single();
        sent.Upload.Visibility.ShouldBe(YouTubeVisibility.Unlisted);
        sent.Upload.Title.ShouldBe($"{demo.ProjectName}: Sprint 23 demo");
        sent.Upload.ContentType.ShouldBe("video/mp4");
        sent.Content.ToArray().ShouldBe(demo.Video);
        var row = await StoredAsync(demo.SprintId);
        row.State.ShouldBe("published");
        row.VideoId.ShouldBe(sent.VideoId);
        row.Privacy.ShouldBe("unlisted");
        row.Failure.ShouldBeNull();
        row.AttemptedAt.ShouldNotBeNull();
    }

    [Test]
    public async Task Publish_ShouldPutChaptersInTheDescription()
    {
        var demo = await ArrangeAsync(chapters: Chapters(("Intro", 0m), ("Search <fast>", 75.9m), ("Wrap up", 3725m)));

        await Publisher().PublishDueAsync();

        Fake.Uploads.Single().Upload.Description.ShouldBe("0:00 Intro\n1:15 Search fast\n1:02:05 Wrap up");
        (await StoredAsync(demo.SprintId)).State.ShouldBe("published");
    }

    [Test]
    public async Task Publish_WhenChaptersFileMissing_ShouldStillUploadWithABareDescription()
    {
        var demo = await ArrangeAsync();
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE attachment SET archived_at = now() WHERE id = @id", new { id = demo.ChaptersId });
        }

        await Publisher().PublishDueAsync();

        Fake.Uploads.Single().Upload.Description.ShouldBe(string.Empty);
        (await StoredAsync(demo.SprintId)).State.ShouldBe("published");
    }

    [Test]
    public async Task Publish_WhenQuota_ShouldBeFailedSayingWhyAndKeepAttachment()
    {
        var demo = await ArrangeAsync();
        var before = await PointersAsync(demo.SprintId);
        Fake.FailWith(YouTubeFailureKind.Quota);

        await Publisher().PublishDueAsync();

        var row = await StoredAsync(demo.SprintId);
        row.State.ShouldBe("failed");
        row.Failure.ShouldBe("YouTube's daily upload quota for this project is used up. Try again tomorrow.");
        row.VideoId.ShouldBeNull();
        (await LiveAsync(demo.VideoId)).ShouldBeTrue();
        (await LiveAsync(demo.ChaptersId)).ShouldBeTrue();
        (await PointersAsync(demo.SprintId)).ShouldBe(before);

        // A failure waits for a person: with YouTube answering again, another pass does not try the sprint.
        Fake.FailWith(null);
        await Publisher().PublishDueAsync();
        Fake.Uploads.ShouldBeEmpty();
        (await StoredAsync(demo.SprintId)).State.ShouldBe("failed");
    }

    [Test]
    public async Task Publish_WhenRevoked_ShouldBeFailedSayingWhy()
    {
        var demo = await ArrangeAsync();
        Fake.FailWith(YouTubeFailureKind.Revoked);

        await Publisher().PublishDueAsync();

        var row = await StoredAsync(demo.SprintId);
        row.State.ShouldBe("failed");
        row.Failure.ShouldBe("Access to the YouTube channel was removed. Connect it again.");
        Fake.Uploads.ShouldBeEmpty();
    }

    [Test]
    public async Task Publish_WhenReadBackDiffers_ShouldRecordWhatYouTubeSaid()
    {
        var demo = await ArrangeAsync("unlisted");
        Fake.ForcedVisibility = YouTubeVisibility.Private;

        await Publisher().PublishDueAsync();

        Fake.Uploads.Single().Upload.Visibility.ShouldBe(YouTubeVisibility.Unlisted);
        var row = await StoredAsync(demo.SprintId);
        row.State.ShouldBe("published");
        row.Privacy.ShouldBe("private");
        row.VideoId.ShouldBe(Fake.Uploads.Single().VideoId);
    }

    [Test]
    public async Task Publish_WhenNoChannel_ShouldReturnToNone()
    {
        var none = await ArrangeAsync(channelVisibility: null);
        var disconnected = await ArrangeAsync("unlisted", disconnected: true);

        await Publisher().PublishDueAsync();

        Fake.Uploads.ShouldBeEmpty();
        (await StoredAsync(none.SprintId)).State.ShouldBe("none");
        (await StoredAsync(disconnected.SprintId)).State.ShouldBe("none");
    }

    [Test]
    [CancelAfter(90000)]
    public async Task Publish_WhenTwoRunners_ShouldUploadOnce()
    {
        var gate = new GatedYouTubeClient();
        _client = gate;
        var demo = await ArrangeAsync();

        var first = Publisher().PublishDueAsync();
        await gate.FirstUploadReached;

        // The first runner is mid-upload. A second one that took the same sprint would upload it again (the gate lets a second arrival straight through).
        var second = await Publisher().PublishDueAsync();
        gate.Open();
        var firstPublished = await first;

        second.ShouldBe(0);
        firstPublished.ShouldBe(1);
        gate.Arrivals.ShouldBe(1);
        gate.Inner.Uploads.Count.ShouldBe(1);
        (await StoredAsync(demo.SprintId)).State.ShouldBe("published");
    }

    [Test]
    public async Task Publish_WhenAttachmentArchived_ShouldBeFailedSayingWhy()
    {
        var demo = await ArrangeAsync();
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE attachment SET archived_at = now() WHERE id = @id", new { id = demo.VideoId });
        }

        await Publisher().PublishDueAsync();

        var row = await StoredAsync(demo.SprintId);
        row.State.ShouldBe("failed");
        row.Failure.ShouldStartWith("The demo video is no longer on the work item");
        Fake.Uploads.ShouldBeEmpty();
        (await LiveAsync(demo.VideoId)).ShouldBeFalse();
        (await PointersAsync(demo.SprintId)).VideoPointer.ShouldBe(demo.VideoId);
    }

    [Test]
    public async Task Retry_WhenFailed_ShouldSetPending()
    {
        var demo = await ArrangeAsync(state: "failed", failure: "YouTube's daily upload quota for this project is used up. Try again tomorrow.");
        await WarnAsync(demo.SprintId);
        var changes = Channel.CreateUnbounded<Guid>();
        using var subscription = SubscribeToDemoChanges(demo.ProjectId, changes.Writer);

        using var response = await Api.ActingAs(TestUser.Joel).PostJsonAsync($"api/sprints/{demo.SprintId}/demo/youtube/retry");

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        var dto = JsonSerializer.Deserialize<SprintDemoDto>(text, Wire)!;
        dto.YouTube.State.ShouldBe(YouTubeDemoState.Pending);
        dto.YouTube.FailureMessage.ShouldBeNull();
        var row = await StoredAsync(demo.SprintId);
        row.State.ShouldBe("pending");
        row.Failure.ShouldBeNull();
        row.AttemptedAt.ShouldBeNull();
        (await WarningAsync(false, demo.SprintId)).ShouldBeNull();
        (await LiveAsync(demo.VideoId)).ShouldBeTrue();
        await ShouldArriveAsync(changes.Reader, demo.SprintId);

        await Publisher().PublishDueAsync();
        (await StoredAsync(demo.SprintId)).State.ShouldBe("published");
    }

    [Test]
    public async Task Retry_WhenNotFailed_ShouldConflict()
    {
        var pending = await ArrangeAsync(state: "pending");
        var published = await ArrangeAsync(state: "published");

        using var onPending = await Api.ActingAs(TestUser.Joel).PostJsonAsync($"api/sprints/{pending.SprintId}/demo/youtube/retry");
        using var onPublished = await Api.ActingAs(TestUser.Joel).PostJsonAsync($"api/sprints/{published.SprintId}/demo/youtube/retry");

        onPending.StatusCode.ShouldBe(HttpStatusCode.Conflict, await onPending.Content.ReadAsStringAsync());
        onPublished.StatusCode.ShouldBe(HttpStatusCode.Conflict, await onPublished.Content.ReadAsStringAsync());
        (await StoredAsync(pending.SprintId)).State.ShouldBe("pending");
        (await StoredAsync(published.SprintId)).State.ShouldBe("published");
    }

    [Test]
    public async Task Retry_WhenNotMember_ShouldBeNotFound()
    {
        var demo = await ArrangeAsync(state: "failed", failure: "YouTube refused the request.");

        using var response = await Api.ActingAs(TestUser.Priya).PostJsonAsync($"api/sprints/{demo.SprintId}/demo/youtube/retry");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound, await response.Content.ReadAsStringAsync());
        (await StoredAsync(demo.SprintId)).State.ShouldBe("failed");
    }

    [Test]
    public async Task Publish_ShouldPublishSprintDemoChanged()
    {
        var changes = Channel.CreateUnbounded<Guid>();
        using var subscription = SubscribeToDemoChanges(null, changes.Writer);

        // One pass per outcome, so each event is the one its own outcome sent.
        var published = await ArrangeAsync();
        await Publisher().PublishDueAsync();
        (await StoredAsync(published.SprintId)).State.ShouldBe("published");

        var failed = await ArrangeAsync();
        Fake.FailWith(YouTubeFailureKind.Quota);
        await Publisher().PublishDueAsync();
        Fake.FailWith(null);
        (await StoredAsync(failed.SprintId)).State.ShouldBe("failed");

        var none = await ArrangeAsync(channelVisibility: null);
        await Publisher().PublishDueAsync();
        (await StoredAsync(none.SprintId)).State.ShouldBe("none");

        await ShouldArriveAsync(changes.Reader, published.SprintId);
        await ShouldArriveAsync(changes.Reader, failed.SprintId);
        await ShouldArriveAsync(changes.Reader, none.SprintId);
    }

    private IDisposable SubscribeToDemoChanges(Guid? projectId, ChannelWriter<Guid> changes)
        => Host.Services.GetRequiredService<IProjectEvents>().Subscribe(projectId, e =>
        {
            if (e is SprintDemoChanged changed)
            {
                changes.TryWrite(changed.SprintId);
            }

            return Task.CompletedTask;
        });

    // The bus hands events to a subscriber on a task of its own, so one can arrive after the call that published it returned.
    // Events keep their order: this reads up to the sprint's own and drops those before it.
    private static async Task ShouldArriveAsync(ChannelReader<Guid> changes, Guid sprintId)
    {
        using var bound = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (await changes.ReadAsync(bound.Token) != sprintId)
        {
            // Another sprint's event.
        }
    }

    // A delivered Feature demo pending a forward, in a project of its own with a connected channel: the sprint arranged above, turned into one.
    private async Task<(Arranged Sprint, FeatureDemoArranged Feature)> ArrangeFeatureAsync()
    {
        var sprint = await ArrangeAsync(state: "none");
        await using var database = await OpenDatabaseAsync();
        var feature = await FeatureDemoRows.ReadyAsync(database, await FeatureDemoRows.FinishedFeatureAsync(database, sprint.ProjectId));
        var videoId = await AddFileAsync(feature.ItemId!.Value, "feature-demo.mp4", "video/mp4", sprint.Video);
        await database.ExecuteAsync(
            "UPDATE feature_demo SET video_attachment_id = @videoId, youtube_state = 'pending' WHERE feature_id = @FeatureId", new { videoId, feature.FeatureId });
        return (sprint, feature);
    }

    private async Task<Stored> FeatureStoredAsync(Guid featureId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<Stored>(
            """
            SELECT youtube_state AS State, youtube_video_id AS VideoId, youtube_privacy AS Privacy, youtube_failure AS Failure, youtube_attempted_at AS AttemptedAt
            FROM feature_demo WHERE feature_id = @featureId
            """,
            new { featureId });
    }

    [Test]
    public async Task Publish_WhenFeatureAndSprintDemosWait_ShouldSendEachOnce()
    {
        var sprint = await ArrangeAsync();
        var (_, feature) = await ArrangeFeatureAsync();
        var changed = Channel.CreateUnbounded<Guid>();
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>().Subscribe(feature.ProjectId, e =>
        {
            if (e is FeatureDemoChanged demo)
            {
                changed.Writer.TryWrite(demo.FeatureId);
            }

            return Task.CompletedTask;
        });

        var first = await Publisher().PublishDueAsync();
        var second = await Publisher().PublishDueAsync();

        (first, second, Fake.Uploads.Count).ShouldBe((2, 0, 2));
        await using var database = await OpenDatabaseAsync();
        var name = await database.ExecuteScalarAsync<string>("SELECT name FROM project WHERE id = @ProjectId", new { feature.ProjectId });
        Fake.Uploads.Select(u => u.Upload.Title).ShouldContain($"{name}: Guest checkout demo");
        var row = await FeatureStoredAsync(feature.FeatureId);
        (row.State, row.Privacy).ShouldBe(("published", "unlisted"));
        row.VideoId.ShouldNotBeNullOrEmpty();
        (await StoredAsync(sprint.SprintId)).State.ShouldBe("published");
        await ShouldArriveAsync(changed.Reader, feature.FeatureId);
    }

    [Test]
    public async Task Publish_WhenTheFeatureIsRemoved_ShouldLeaveItsDemoWaiting()
    {
        var (_, feature) = await ArrangeFeatureAsync();
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync(
                """
                UPDATE work_item w SET state_id = (
                    SELECT s.id FROM state s WHERE s.project_id = w.project_id AND s.type = 'feature' AND s.category = 'removed' LIMIT 1)
                WHERE w.id = @FeatureId
                """,
                new { feature.FeatureId });
        }

        await Publisher().PublishDueAsync();

        Fake.Uploads.ShouldBeEmpty();
        (await FeatureStoredAsync(feature.FeatureId)).State.ShouldBe("pending");
    }

    [Test]
    public async Task Publish_WhenAFeatureDemoIsRemadeMidSend_ShouldNotRecordTheOldOutcome()
    {
        var gate = new GatedYouTubeClient();
        _client = gate;
        var (sprint, feature) = await ArrangeFeatureAsync();

        var running = Publisher().PublishDueAsync();
        await gate.FirstUploadReached;
        await using (var database = await OpenDatabaseAsync())
        {
            var remade = await AddFileAsync(feature.ItemId!.Value, "remade.mp4", "video/mp4", sprint.Video);
            // attempted_at keeps this pass from claiming the new video.
            await database.ExecuteAsync(
                "UPDATE feature_demo SET video_attachment_id = @remade, youtube_attempted_at = now() WHERE feature_id = @FeatureId", new { remade, feature.FeatureId });
        }

        gate.Open();
        await running;

        var row = await FeatureStoredAsync(feature.FeatureId);
        (row.State, row.VideoId).ShouldBe(("pending", null));
    }

    [Test]
    public async Task Publish_WhenTheHostStopsMidSend_ShouldGiveAFeatureDemoBack()
    {
        var gate = new GatedYouTubeClient();
        _client = gate;
        var (_, feature) = await ArrangeFeatureAsync();
        using var stopping = new CancellationTokenSource();

        var running = Publisher().PublishDueAsync(stopping.Token);
        await gate.FirstUploadReached;
        await stopping.CancelAsync();
        gate.Open();

        await Should.ThrowAsync<OperationCanceledException>(() => running);
        var row = await FeatureStoredAsync(feature.FeatureId);
        (row.State, row.AttemptedAt).ShouldBe(("pending", null));
    }

    [Test]
    public async Task Publish_ShouldLogNoToken()
    {
        var ok = await ArrangeAsync();
        var quota = await ArrangeAsync();
        await Publisher().PublishDueAsync();
        Fake.FailWith(YouTubeFailureKind.Quota);
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE sprint SET demo_youtube_state = 'pending', demo_youtube_attempted_at = NULL WHERE id = @id", new { id = ok.SprintId });
        }

        await Publisher().PublishDueAsync();

        var mine = _logs.Events.Where(e => e.Contains("DemoYouTubePublisher", StringComparison.Ordinal)).ToList();
        mine.ShouldContain(e => e.Contains(ok.SprintId.ToString(), StringComparison.OrdinalIgnoreCase));
        mine.ShouldContain(e => e.StartsWith("Warning", StringComparison.Ordinal));
        mine.ShouldNotContain(e => e.Contains("access-", StringComparison.Ordinal) || e.Contains("refresh-", StringComparison.Ordinal) || e.Contains("client-secret", StringComparison.Ordinal));
        _ = quota;
    }

    private const string RefusedWarning =
        "YouTube didn't take the thumbnail, so it picked a frame: YouTube refused the thumbnail. A channel can use custom thumbnails once its phone number is verified on YouTube. Set it in YouTube Studio.";

    private static readonly byte[] Thumbnail = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];

    private async Task WarnAsync(Guid sprintId)
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE sprint SET demo_youtube_warning = 'An old warning.' WHERE id = @sprintId", new { sprintId });
    }

    private async Task<string?> WarningAsync(bool ofFeature, Guid id)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<string?>(
            ofFeature ? "SELECT youtube_warning FROM feature_demo WHERE feature_id = @id" : "SELECT demo_youtube_warning FROM sprint WHERE id = @id", new { id });
    }

    // A pending demo of either kind, with a thumbnail unless told otherwise. Id is the sprint's or the Feature's.
    private async Task<(Guid Id, Guid ProjectId)> ArrangeThumbnailAsync(bool ofFeature, bool thumbnail = true)
    {
        await using var database = await OpenDatabaseAsync();
        if (ofFeature)
        {
            var (_, feature) = await ArrangeFeatureAsync();
            Guid? image = thumbnail ? await AddFileAsync(feature.ItemId!.Value, "feature-demo-thumbnail.png", "image/png", Thumbnail) : null;
            await database.ExecuteAsync("UPDATE feature_demo SET thumbnail_attachment_id = @image WHERE feature_id = @FeatureId", new { image, feature.FeatureId });
            return (feature.FeatureId, feature.ProjectId);
        }

        var demo = await ArrangeAsync();
        Guid? picture = thumbnail ? await AddFileAsync(demo.ItemId, "sprint-demo-thumbnail.png", "image/png", Thumbnail) : null;
        await database.ExecuteAsync("UPDATE sprint SET demo_thumbnail_attachment_id = @picture WHERE id = @SprintId", new { picture, demo.SprintId });
        return (demo.SprintId, demo.ProjectId);
    }

    private Task<Stored> OutcomeAsync(bool ofFeature, Guid id) => ofFeature ? FeatureStoredAsync(id) : StoredAsync(id);

    private UsageEvent SentEvent(bool ofFeature, Guid projectId)
        => ((RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()).Events
            .Single(e => e.ProjectId == projectId && e.Name == (ofFeature ? UsageEventNames.FeatureDemoYouTubeSent : UsageEventNames.SprintDemoYouTubeSent));

    [TestCase(false)]
    [TestCase(true)]
    public async Task Publish_WhenTheDemoHasAThumbnail_ShouldSetItOnTheVideo(bool ofFeature)
    {
        var (id, projectId) = await ArrangeThumbnailAsync(ofFeature);

        await Publisher().PublishDueAsync();

        var row = await OutcomeAsync(ofFeature, id);
        row.State.ShouldBe("published");
        var set = Fake.ThumbnailOf(row.VideoId!).ShouldNotBeNull();
        (set.ContentType, Convert.ToHexString(set.Content.ToArray())).ShouldBe(("image/png", Convert.ToHexString(Thumbnail)));
        (await WarningAsync(ofFeature, id)).ShouldBeNull();
        var sent = SentEvent(ofFeature, projectId);
        (sent.Outcome, sent.Properties[UsageProps.Thumbnail]).ShouldBe((UsageOutcome.Ok, true));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Publish_WhenYouTubeRefusesTheThumbnail_ShouldPublishAndKeepTheWarning(bool ofFeature)
    {
        var (id, projectId) = await ArrangeThumbnailAsync(ofFeature);
        Fake.RefuseThumbnails = true;

        await Publisher().PublishDueAsync();

        var row = await OutcomeAsync(ofFeature, id);
        (row.State, row.Failure, row.VideoId).ShouldBe(("published", null, Fake.Uploads.Single().VideoId));
        (await WarningAsync(ofFeature, id)).ShouldBe(RefusedWarning);
        var sent = SentEvent(ofFeature, projectId);
        (sent.Outcome, sent.Properties[UsageProps.Thumbnail]).ShouldBe((UsageOutcome.Ok, false));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Publish_WhenTheDemoHasNoThumbnail_ShouldNotAskYouTubeAndWarnNothing(bool ofFeature)
    {
        var asked = 0;
        _client = new FaultingYouTubeClient { BeforeThumbnail = () => asked++ };
        var (id, projectId) = await ArrangeThumbnailAsync(ofFeature, thumbnail: false);

        await Publisher().PublishDueAsync();

        (await OutcomeAsync(ofFeature, id)).State.ShouldBe("published");
        asked.ShouldBe(0);
        (await WarningAsync(ofFeature, id)).ShouldBeNull();
        SentEvent(ofFeature, projectId).Properties[UsageProps.Thumbnail].ShouldBe(false);
    }

    [Test]
    public async Task Publish_WhenTheThumbnailFailsInAnotherWay_ShouldStillPublish()
    {
        _client = new FaultingYouTubeClient { BeforeThumbnail = () => throw new IOException("The disk is gone.") };
        var (id, _) = await ArrangeThumbnailAsync(ofFeature: false);

        await Publisher().PublishDueAsync();

        (await StoredAsync(id)).State.ShouldBe("published");
        (await WarningAsync(false, id)).ShouldBe("ShipLean could not send the thumbnail, so YouTube picked a frame. Set it in YouTube Studio.");
    }

    // Given back instead, the demo would be sent again by the next host, and the channel would have it twice.
    [Test]
    public async Task Publish_WhenTheHostStopsDuringTheThumbnail_ShouldStillRecordTheVideo()
    {
        using var stopping = new CancellationTokenSource();
        _client = new FaultingYouTubeClient { BeforeThumbnail = stopping.Cancel };
        var (id, _) = await ArrangeThumbnailAsync(ofFeature: false);

        await Should.ThrowAsync<OperationCanceledException>(() => Publisher().PublishDueAsync(stopping.Token));

        var row = await StoredAsync(id);
        (row.State, row.VideoId).ShouldBe(("published", Fake.Uploads.Single().VideoId));
        Fake.ThumbnailOf(row.VideoId!).ShouldNotBeNull();
    }

    // The first runner never gets past the thumbnail, as when its process is killed there, and its lease runs out.
    [TestCase(false)]
    [TestCase(true)]
    public async Task Publish_WhenTheProcessDiesDuringTheThumbnail_ShouldNotSendTheVideoAgain(bool ofFeature)
    {
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = new FaultingYouTubeClient();
        client.DuringThumbnail = () =>
        {
            client.DuringThumbnail = null;
            reached.SetResult();
            return dead.Task;
        };
        _client = client;
        var (id, _) = await ArrangeThumbnailAsync(ofFeature);
        var died = Publisher().PublishDueAsync();
        await reached.Task;
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync(
                ofFeature
                    ? "UPDATE feature_demo SET youtube_attempted_at = '2000-01-01T00:00:00Z' WHERE feature_id = @id"
                    : "UPDATE sprint SET demo_youtube_attempted_at = '2000-01-01T00:00:00Z' WHERE id = @id",
                new { id });
        }

        var sentAgain = await Publisher().PublishDueAsync();
        var row = await OutcomeAsync(ofFeature, id);
        dead.SetResult();
        await died;

        sentAgain.ShouldBe(0);
        (row.State, row.VideoId).ShouldBe(("published", Fake.Uploads.ShouldHaveSingleItem().VideoId));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Publish_WhenTheDemoIsRemadeDuringTheThumbnail_ShouldNotWarnOnTheNewOne(bool ofFeature)
    {
        var client = new FaultingYouTubeClient();
        _client = client;
        var (id, _) = await ArrangeThumbnailAsync(ofFeature);
        client.Inner.RefuseThumbnails = true;
        // What a delivery writes; attempted_at keeps this pass from claiming the new video.
        client.DuringThumbnail = async () =>
        {
            await using var database = await OpenDatabaseAsync();
            await database.ExecuteAsync(
                ofFeature
                    ? "UPDATE feature_demo SET youtube_state = 'pending', youtube_video_id = NULL, youtube_attempted_at = now() WHERE feature_id = @id"
                    : "UPDATE sprint SET demo_youtube_state = 'pending', demo_youtube_video_id = NULL, demo_youtube_attempted_at = now() WHERE id = @id",
                new { id });
        };

        await Publisher().PublishDueAsync();

        (await OutcomeAsync(ofFeature, id)).State.ShouldBe("pending");
        (await WarningAsync(ofFeature, id)).ShouldBeNull();
    }

    [Test]
    public async Task Publish_WhenTheSendFails_ShouldCountAnError()
    {
        var (id, projectId) = await ArrangeThumbnailAsync(ofFeature: false);
        Fake.FailWith(YouTubeFailureKind.Quota);

        await Publisher().PublishDueAsync();

        (await StoredAsync(id)).State.ShouldBe("failed");
        var sent = SentEvent(ofFeature: false, projectId);
        (sent.Outcome, sent.Properties.ContainsKey(UsageProps.Thumbnail)).ShouldBe((UsageOutcome.Error, false));
    }
}
