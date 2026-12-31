using System.Threading.Channels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Fakes.YouTube;
using ShipLean.Application.Features.Demos.Videos.Deletes;
using ShipLean.Application.Integrations;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Videos;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Videos;

// IPublishedVideoDeletes over the real database, with the fake YouTube client: what happens between picking a video and marking it.
[TestFixture]
public class PublishedVideoDeletesTests : ApiFixture
{
    private static readonly DateTimeOffset Connected = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private readonly FaultingYouTubeClient _client = new();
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

    private sealed record Acting(Guid Id) : ICurrentUser;

    private sealed record Row(string State, Guid? DeletedBy, string? DeletedAgent);

    [SetUp]
    public void Reset()
    {
        _wrapped = null;
    }

    private async Task<Arranged> ArrangeAsync()
    {
        _settings.Client = new YouTubeClientSettings("client-id", "client-secret");
        await using var database = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin));
        var itemId = await new WorkItemBuilder(project.Id).WithType("story").InsertAsync(database);
        var issued = await _client.Inner.ExchangeCodeAsync(_settings.Client, "code", "https://x.test/cb", CancellationToken.None);
        var stored = Host.Services.GetRequiredService<IntegrationTokens>().Protect(issued.RefreshToken);
        await PublishedVideoRows.InsertChannelAsync(database, project.Id, "UC-one", "First channel", stored, Connected);
        return new Arranged(project.Id, itemId);
    }

    private async Task<string> OnYouTubeAsync()
    {
        using var content = new MemoryStream([1]);
        return await _client.Inner.UploadAsync(
            "access", new YouTubeUpload("Saved cards", string.Empty, YouTubeVisibility.Unlisted, "video/mp4"), content, 1, CancellationToken.None);
    }

    private async Task<PublishedVideo> PickAsync(Guid itemId, string videoId)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPublishedVideos>().PickAsync(itemId, videoId);
    }

    // Outside a request there is no signed-in user, so the test says who is acting.
    private async Task<bool> DeleteAsync(PublishedVideo video, CancellationToken cancellationToken = default)
    {
        using var scope = Host.Services.CreateScope();
        var deletes = ActivatorUtilities.CreateInstance<PublishedVideoDeletes>(scope.ServiceProvider, new Acting(SeedIds.Users.Joel));
        return await deletes.DeleteAsync(video, "Claude (unverified)", cancellationToken);
    }

    private async Task<Row> ReplacedRowAsync(Guid rowId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<Row>(
            "SELECT youtube_state AS State, youtube_deleted_by AS DeletedBy, youtube_deleted_agent AS DeletedAgent FROM sprint_demo_replaced_video WHERE id = @rowId",
            new { rowId });
    }

    [Test]
    public async Task Delete_WhenTheDemoWasRemadeMeanwhile_ShouldMarkTheReplacedVideo()
    {
        var arranged = await ArrangeAsync();
        var (oldId, newId) = (await OnYouTubeAsync(), await OnYouTubeAsync());
        await using var database = await OpenDatabaseAsync();
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: oldId);
        var picked = await PickAsync(arranged.ItemId, oldId);
        // The demo is delivered again and its new video published before the delete writes.
        var replacedRow = await PublishedVideoRows.InsertReplacedDemoAsync(database, sprintId, arranged.ItemId, oldId);
        await database.ExecuteAsync("UPDATE sprint SET demo_youtube_video_id = @newId WHERE id = @sprintId", new { newId, sprintId });

        var gone = await DeleteAsync(picked);

        gone.ShouldBeFalse();
        (await ReplacedRowAsync(replacedRow)).ShouldBe(new Row("deleted", SeedIds.Users.Joel, "Claude (unverified)"));
        var current = await database.ExecuteScalarAsync<string>("SELECT demo_youtube_state FROM sprint WHERE id = @sprintId", new { sprintId });
        current.ShouldBe("published");
    }

    [Test]
    public async Task Delete_WhenTheFeatureDemoWasRemadeMeanwhile_ShouldMarkTheReplacedVideoAndTellOpenPages()
    {
        var arranged = await ArrangeAsync();
        var (oldId, newId) = (await OnYouTubeAsync(), await OnYouTubeAsync());
        await using var database = await OpenDatabaseAsync();
        var feature = await FeatureDemoRows.ReadyAsync(database, await FeatureDemoRows.FinishedFeatureAsync(database, arranged.ProjectId));
        await database.ExecuteAsync(
            "UPDATE feature_demo SET youtube_state = 'published', youtube_video_id = @oldId, youtube_privacy = 'unlisted', youtube_attempted_at = now() WHERE feature_id = @FeatureId",
            new { oldId, feature.FeatureId });
        var picked = await PickAsync(feature.ItemId!.Value, oldId);
        await FeatureDemoRows.ReplacedVideoAsync(database, feature, oldId);
        await database.ExecuteAsync("UPDATE feature_demo SET youtube_video_id = @newId WHERE feature_id = @FeatureId", new { newId, feature.FeatureId });
        var heard = Channel.CreateUnbounded<ProjectEvent>();
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>()
            .Subscribe(arranged.ProjectId, projectEvent => heard.Writer.WriteAsync(projectEvent).AsTask());

        var gone = await DeleteAsync(picked);

        gone.ShouldBeFalse();
        var states = await database.QuerySingleAsync<(string Current, string Replaced)>(
            "SELECT d.youtube_state, r.youtube_state FROM feature_demo d JOIN feature_demo_replaced_video r ON r.feature_id = d.feature_id WHERE d.feature_id = @FeatureId",
            new { feature.FeatureId });
        states.ShouldBe(("published", "deleted"));
        using var limit = new CancellationTokenSource(Wait);
        (await heard.Reader.ReadAsync(limit.Token)).ShouldBe(new FeatureDemoChanged(arranged.ProjectId, feature.FeatureId));
    }

    [Test]
    public async Task Delete_ShouldTellOpenPages()
    {
        var arranged = await ArrangeAsync();
        var (itemVideo, demo, old) = (await OnYouTubeAsync(), await OnYouTubeAsync(), await OnYouTubeAsync());
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: itemVideo);
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(
            database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: demo, attached: PublishedVideoRows.Attached.None);
        await PublishedVideoRows.InsertReplacedDemoAsync(database, sprintId, arranged.ItemId, old);
        var heard = Channel.CreateUnbounded<ProjectEvent>();
        using var subscription = Host.Services.GetRequiredService<IProjectEvents>()
            .Subscribe(arranged.ProjectId, projectEvent => heard.Writer.WriteAsync(projectEvent).AsTask());

        foreach (var videoId in new[] { itemVideo, demo, old })
        {
            await DeleteAsync(await PickAsync(arranged.ItemId, videoId));
        }

        using var limit = new CancellationTokenSource(Wait);
        ProjectEvent[] events = [await heard.Reader.ReadAsync(limit.Token), await heard.Reader.ReadAsync(limit.Token), await heard.Reader.ReadAsync(limit.Token)];
        events.ShouldBe(
        [
            new AttachmentsChanged(arranged.ProjectId, arranged.ItemId),
            new SprintDemoChanged(arranged.ProjectId, sprintId),
            new SprintDemoChanged(arranged.ProjectId, sprintId),
        ]);
    }

    [Test]
    public async Task Delete_WhenAnotherCallDeletedItFirst_ShouldAnswerAlreadyGone()
    {
        var arranged = await ArrangeAsync();
        var videoId = await OnYouTubeAsync();
        await using var database = await OpenDatabaseAsync();
        var (rowId, _) = await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: videoId);
        var picked = await PickAsync(arranged.ItemId, videoId);
        // The other call's write lands after this one picked; YouTube still says yes to this one.
        await database.ExecuteAsync(
            "UPDATE item_video SET youtube_state = 'deleted', youtube_deleted_at = now(), youtube_deleted_by = @other WHERE id = @rowId",
            new { other = SeedIds.Users.Priya, rowId });

        var gone = await DeleteAsync(picked);

        gone.ShouldBeTrue();
        var by = await database.ExecuteScalarAsync<Guid>("SELECT youtube_deleted_by FROM item_video WHERE id = @rowId", new { rowId });
        by.ShouldBe(SeedIds.Users.Priya);
    }

    [Test]
    public async Task Delete_WhenTheCallerHangsUpDuringTheCall_ShouldStillDeleteAndMarkIt()
    {
        var arranged = await ArrangeAsync();
        var videoId = await OnYouTubeAsync();
        await using var database = await OpenDatabaseAsync();
        var (rowId, _) = await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: videoId);
        var picked = await PickAsync(arranged.ItemId, videoId);
        using var caller = new CancellationTokenSource();
        _wrapped = new InterruptedClient(_client.Inner, caller.CancelAsync);

        await DeleteAsync(picked, caller.Token);

        _client.Inner.VisibilityOf(videoId).ShouldBeNull();
        var state = await database.ExecuteScalarAsync<string>("SELECT youtube_state FROM item_video WHERE id = @rowId", new { rowId });
        state.ShouldBe("deleted");
    }

    // The fake, with something happening as the delete arrives. A call given a token that is then cancelled stops, as an HTTP call would.
    private sealed class InterruptedClient(FakeYouTubeClient inner, Func<Task> meanwhile) : IYouTubeClient
    {
        public async Task DeleteAsync(string accessToken, string videoId, CancellationToken cancellationToken)
        {
            await meanwhile();
            cancellationToken.ThrowIfCancellationRequested();
            await inner.DeleteAsync(accessToken, videoId, cancellationToken);
        }

        public Task<string> AccessTokenAsync(YouTubeClientSettings client, string refreshToken, CancellationToken cancellationToken) => inner.AccessTokenAsync(client, refreshToken, cancellationToken);

        public string AuthorizationUrl(YouTubeClientSettings client, string redirectUri, string state) => inner.AuthorizationUrl(client, redirectUri, state);

        public Task<YouTubeTokens> ExchangeCodeAsync(YouTubeClientSettings client, string code, string redirectUri, CancellationToken cancellationToken) => inner.ExchangeCodeAsync(client, code, redirectUri, cancellationToken);

        public Task RevokeAsync(YouTubeClientSettings client, string refreshToken, CancellationToken cancellationToken) => inner.RevokeAsync(client, refreshToken, cancellationToken);

        public Task<YouTubeChannel> ChannelAsync(string accessToken, CancellationToken cancellationToken) => inner.ChannelAsync(accessToken, cancellationToken);

        public Task<string> UploadAsync(string accessToken, YouTubeUpload upload, Stream content, long length, CancellationToken cancellationToken) => inner.UploadAsync(accessToken, upload, content, length, cancellationToken);

        public Task<YouTubeVisibility> ReadPrivacyAsync(string accessToken, string videoId, CancellationToken cancellationToken) => inner.ReadPrivacyAsync(accessToken, videoId, cancellationToken);

        public Task<YouTubeVisibility> SetPrivacyAsync(string accessToken, string videoId, YouTubeVisibility visibility, CancellationToken cancellationToken) => inner.SetPrivacyAsync(accessToken, videoId, visibility, cancellationToken);

        public Task SetThumbnailAsync(string accessToken, string videoId, Stream image, long length, string contentType, CancellationToken cancellationToken) => inner.SetThumbnailAsync(accessToken, videoId, image, length, contentType, cancellationToken);

        public Task AddToPlaylistAsync(string accessToken, string playlistId, string videoId, CancellationToken cancellationToken) => inner.AddToPlaylistAsync(accessToken, playlistId, videoId, cancellationToken);
    }
}
