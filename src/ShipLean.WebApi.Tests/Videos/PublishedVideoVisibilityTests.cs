using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Fakes.YouTube;
using ShipLean.Application.Features.Demos.Videos.Visibility;
using ShipLean.Application.Integrations;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Videos;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.WorkItems.Store;

namespace ShipLean.WebApi.Tests.Videos;

// IPublishedVideoVisibility over the real database, with the fake YouTube client: what can happen between picking a video and recording the change.
[TestFixture]
public class PublishedVideoVisibilityTests : ApiFixture
{
    private static readonly DateTimeOffset Connected = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    // One fake for the fixture: a new one would hand out the same video ids again.
    private readonly FakeYouTubeClient _client = new();
    private IYouTubeClient? _wrapped;
    private readonly FixedYouTubeSettings _settings = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IYouTubeClient>();
        services.AddScoped<IYouTubeClient>(_ => _wrapped ?? _client);
        services.RemoveAll<IYouTubeSettings>();
        services.AddSingleton<IYouTubeSettings>(_settings);
    };

    private sealed record Arranged(Guid ProjectId, Guid ItemId);

    [SetUp]
    public void Reset()
    {
        _wrapped = null;
    }

    private async Task<Arranged> ArrangeAsync()
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin));
        var itemId = await new WorkItemBuilder(project.Id).WithType("story").InsertAsync(database);
        var issued = await _client.ExchangeCodeAsync(_settings.Client!, "code", "https://x.test/cb", CancellationToken.None);
        var stored = Host.Services.GetRequiredService<IntegrationTokens>().Protect(issued.RefreshToken);
        await PublishedVideoRows.InsertChannelAsync(database, project.Id, "UC-fake-channel", "Fake channel", stored, Connected);
        return new Arranged(project.Id, itemId);
    }

    private async Task<string> UploadAsync()
    {
        using var content = new MemoryStream([1]);
        return await _client.UploadAsync("token", new YouTubeUpload("Saved cards", "", YouTubeVisibility.Unlisted, "video/mp4"), content, 1, CancellationToken.None);
    }

    private async Task<PublishedVideo> PickAsync(Guid itemId, string videoId)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPublishedVideos>().PickAsync(itemId, videoId);
    }

    // The service as registered, but publishing to a bus the test can read.
    private async Task<YouTubeVisibility> SetAsync(PublishedVideo video, IProjectEvents events, CancellationToken cancellationToken = default)
    {
        using var scope = Host.Services.CreateScope();
        var service = ActivatorUtilities.CreateInstance<PublishedVideoVisibility>(scope.ServiceProvider, events);
        return await service.SetAsync(video, YouTubeVisibility.Private, cancellationToken);
    }

    private async Task<string?> PrivacyAsync(string sql, string videoId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<string?>(sql, new { videoId });
    }

    private const string ReplacedSql = "SELECT youtube_privacy FROM sprint_demo_replaced_video WHERE youtube_video_id = @videoId";

    [Test]
    public async Task Set_WhenTheDemoWasRemadeMeanwhile_ShouldRecordItOnTheReplacedVideo()
    {
        var arranged = await ArrangeAsync();
        var (old, remade) = (await UploadAsync(), await UploadAsync());
        await using var database = await OpenDatabaseAsync();
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: old);
        var picked = await PickAsync(arranged.ItemId, old);
        await PublishedVideoRows.InsertReplacedDemoAsync(database, sprintId, arranged.ItemId, old);
        await database.ExecuteAsync("UPDATE sprint SET demo_youtube_video_id = @remade WHERE id = @sprintId", new { remade, sprintId });

        await SetAsync(picked, new RecordingProjectEvents());

        (await PrivacyAsync(ReplacedSql, old)).ShouldBe("private");
        (await PrivacyAsync("SELECT demo_youtube_privacy FROM sprint WHERE demo_youtube_video_id = @videoId", remade)).ShouldBe("unlisted");
    }

    [Test]
    public async Task SetVisibility_WhenFeatureDemo_ShouldChangeIt()
    {
        var arranged = await ArrangeAsync();
        var (old, current) = (await UploadAsync(), await UploadAsync());
        await using var database = await OpenDatabaseAsync();
        var feature = await FeatureDemoRows.ReadyAsync(database, await FeatureDemoRows.FinishedFeatureAsync(database, arranged.ProjectId));
        await database.ExecuteAsync(
            "UPDATE feature_demo SET youtube_state = 'published', youtube_video_id = @current, youtube_privacy = 'unlisted', youtube_attempted_at = now() WHERE feature_id = @FeatureId",
            new { current, feature.FeatureId });
        await FeatureDemoRows.ReplacedVideoAsync(database, feature, old);
        var events = new RecordingProjectEvents();

        await SetAsync(await PickAsync(feature.ItemId!.Value, current), events);
        await SetAsync(await PickAsync(feature.ItemId.Value, old), events);

        (await PrivacyAsync("SELECT youtube_privacy FROM feature_demo WHERE youtube_video_id = @videoId", current)).ShouldBe("private");
        (await PrivacyAsync("SELECT youtube_privacy FROM feature_demo_replaced_video WHERE youtube_video_id = @videoId", old)).ShouldBe("private");
        var changed = new FeatureDemoChanged(arranged.ProjectId, feature.FeatureId);
        events.Published.ShouldBe([changed, changed]);
    }

    [Test]
    public async Task Set_WhenTheFeatureDemoWasRemadeMeanwhile_ShouldRecordItOnTheReplacedVideo()
    {
        var arranged = await ArrangeAsync();
        var (old, remade) = (await UploadAsync(), await UploadAsync());
        await using var database = await OpenDatabaseAsync();
        var feature = await FeatureDemoRows.ReadyAsync(database, await FeatureDemoRows.FinishedFeatureAsync(database, arranged.ProjectId));
        await database.ExecuteAsync(
            "UPDATE feature_demo SET youtube_state = 'published', youtube_video_id = @old, youtube_privacy = 'unlisted', youtube_attempted_at = now() WHERE feature_id = @FeatureId",
            new { old, feature.FeatureId });
        var picked = await PickAsync(feature.ItemId!.Value, old);
        await FeatureDemoRows.ReplacedVideoAsync(database, feature, old);
        await database.ExecuteAsync("UPDATE feature_demo SET youtube_video_id = @remade WHERE feature_id = @FeatureId", new { remade, feature.FeatureId });

        await SetAsync(picked, new RecordingProjectEvents());

        (await PrivacyAsync("SELECT youtube_privacy FROM feature_demo_replaced_video WHERE youtube_video_id = @videoId", old)).ShouldBe("private");
        (await PrivacyAsync("SELECT youtube_privacy FROM feature_demo WHERE youtube_video_id = @videoId", remade)).ShouldBe("unlisted");
    }

    [Test]
    public async Task Set_WhenTheVideoWasDeletedMeanwhile_ShouldBeConflict()
    {
        var arranged = await ArrangeAsync();
        var videoId = await UploadAsync();
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: videoId);
        var picked = await PickAsync(arranged.ItemId, videoId);
        await database.ExecuteAsync(
            "UPDATE item_video SET youtube_state = 'deleted', youtube_deleted_at = now(), youtube_deleted_by = @user WHERE youtube_video_id = @videoId",
            new { videoId, user = SeedIds.Users.Joel });
        var events = new RecordingProjectEvents();

        var refused = await Should.ThrowAsync<ApiException>(async () => await SetAsync(picked, events));

        refused.Code.ShouldBe("conflict");
        refused.Message.ShouldContain("no longer on YouTube");
        (await PrivacyAsync("SELECT youtube_privacy FROM item_video WHERE youtube_video_id = @videoId", videoId)).ShouldBe("unlisted");
        events.Published.ShouldBeEmpty();
    }

    [Test]
    public async Task Set_WhenTheDemoIsDeletedDuringTheYouTubeCall_ShouldBeConflictAndKeepTheRecord()
    {
        var arranged = await ArrangeAsync();
        var videoId = await UploadAsync();
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertSprintDemoAsync(database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: videoId);
        var picked = await PickAsync(arranged.ItemId, videoId);
        _wrapped = new InterruptedClient(_client, () => database.ExecuteAsync(
            "UPDATE sprint SET demo_youtube_state = 'deleted', demo_youtube_deleted_at = now(), demo_youtube_deleted_by = @user WHERE demo_youtube_video_id = @videoId",
            new { videoId, user = SeedIds.Users.Joel }));

        var refused = await Should.ThrowAsync<ApiException>(async () => await SetAsync(picked, new RecordingProjectEvents()));

        refused.Code.ShouldBe("conflict");
        (await PrivacyAsync("SELECT demo_youtube_state || ' ' || demo_youtube_privacy FROM sprint WHERE demo_youtube_video_id = @videoId", videoId))
            .ShouldBe("deleted unlisted");
    }

    [Test]
    public async Task Set_WhenTheReplacedDemoIsDeletedDuringTheYouTubeCall_ShouldBeConflictAndKeepTheRecord()
    {
        var arranged = await ArrangeAsync();
        var videoId = await UploadAsync();
        await using var database = await OpenDatabaseAsync();
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: await UploadAsync());
        await PublishedVideoRows.InsertReplacedDemoAsync(database, sprintId, arranged.ItemId, videoId);
        var picked = await PickAsync(arranged.ItemId, videoId);
        _wrapped = new InterruptedClient(_client, () => database.ExecuteAsync(
            "UPDATE sprint_demo_replaced_video SET youtube_state = 'deleted', youtube_deleted_at = now(), youtube_deleted_by = @user WHERE youtube_video_id = @videoId",
            new { videoId, user = SeedIds.Users.Joel }));

        var refused = await Should.ThrowAsync<ApiException>(async () => await SetAsync(picked, new RecordingProjectEvents()));

        refused.Code.ShouldBe("conflict");
        (await PrivacyAsync("SELECT youtube_state || ' ' || youtube_privacy FROM sprint_demo_replaced_video WHERE youtube_video_id = @videoId", videoId))
            .ShouldBe("deleted unlisted");
    }

    [Test]
    public async Task Set_ShouldTellOpenPages()
    {
        var arranged = await ArrangeAsync();
        var (item, demo, old) = (await UploadAsync(), await UploadAsync(), await UploadAsync());
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: item);
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: demo);
        await PublishedVideoRows.InsertReplacedDemoAsync(database, sprintId, arranged.ItemId, old);
        var events = new RecordingProjectEvents();

        foreach (var videoId in new[] { item, demo, old })
        {
            await SetAsync(await PickAsync(arranged.ItemId, videoId), events);
        }

        events.Published.ShouldBe(
        [
            new AttachmentsChanged(arranged.ProjectId, arranged.ItemId),
            new SprintDemoChanged(arranged.ProjectId, sprintId),
            new SprintDemoChanged(arranged.ProjectId, sprintId),
        ]);
    }

    [Test]
    public async Task Set_WhenTheCallerHangsUpDuringTheYouTubeCall_ShouldStillRecordIt()
    {
        var arranged = await ArrangeAsync();
        var videoId = await UploadAsync();
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: videoId);
        var picked = await PickAsync(arranged.ItemId, videoId);
        using var caller = new CancellationTokenSource();
        _wrapped = new InterruptedClient(_client, caller.CancelAsync);

        await SetAsync(picked, new RecordingProjectEvents(), caller.Token);

        _client.VisibilityOf(videoId).ShouldBe(YouTubeVisibility.Private);
        (await PrivacyAsync("SELECT youtube_privacy FROM item_video WHERE youtube_video_id = @videoId", videoId)).ShouldBe("private");
    }

    // The fake, with something happening as the visibility change arrives. A call given a token that is then cancelled stops, as an HTTP call would.
    private sealed class InterruptedClient(FakeYouTubeClient inner, Func<Task> meanwhile) : IYouTubeClient
    {
        public async Task<YouTubeVisibility> SetPrivacyAsync(string accessToken, string videoId, YouTubeVisibility visibility, CancellationToken cancellationToken)
        {
            await meanwhile();
            cancellationToken.ThrowIfCancellationRequested();
            return await inner.SetPrivacyAsync(accessToken, videoId, visibility, cancellationToken);
        }

        public Task<string> AccessTokenAsync(YouTubeClientSettings client, string refreshToken, CancellationToken cancellationToken) => inner.AccessTokenAsync(client, refreshToken, cancellationToken);

        public string AuthorizationUrl(YouTubeClientSettings client, string redirectUri, string state) => inner.AuthorizationUrl(client, redirectUri, state);

        public Task<YouTubeTokens> ExchangeCodeAsync(YouTubeClientSettings client, string code, string redirectUri, CancellationToken cancellationToken) => inner.ExchangeCodeAsync(client, code, redirectUri, cancellationToken);

        public Task RevokeAsync(YouTubeClientSettings client, string refreshToken, CancellationToken cancellationToken) => inner.RevokeAsync(client, refreshToken, cancellationToken);

        public Task<YouTubeChannel> ChannelAsync(string accessToken, CancellationToken cancellationToken) => inner.ChannelAsync(accessToken, cancellationToken);

        public Task<string> UploadAsync(string accessToken, YouTubeUpload upload, Stream content, long length, CancellationToken cancellationToken) => inner.UploadAsync(accessToken, upload, content, length, cancellationToken);

        public Task<YouTubeVisibility> ReadPrivacyAsync(string accessToken, string videoId, CancellationToken cancellationToken) => inner.ReadPrivacyAsync(accessToken, videoId, cancellationToken);

        public Task DeleteAsync(string accessToken, string videoId, CancellationToken cancellationToken) => inner.DeleteAsync(accessToken, videoId, cancellationToken);

        public Task SetThumbnailAsync(string accessToken, string videoId, Stream image, long length, string contentType, CancellationToken cancellationToken) => inner.SetThumbnailAsync(accessToken, videoId, image, length, contentType, cancellationToken);

        public Task AddToPlaylistAsync(string accessToken, string playlistId, string videoId, CancellationToken cancellationToken) => inner.AddToPlaylistAsync(accessToken, playlistId, videoId, cancellationToken);
    }
}
