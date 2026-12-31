using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Integrations;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Videos;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Videos;

// IPublishedVideos and IYouTubeAccess over the real database, with the fake YouTube client.
[TestFixture]
public class PublishedVideosTests : ApiFixture
{
    private static readonly DateTimeOffset Connected = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Earlier = new(2026, 2, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private FaultingYouTubeClient _client = new();
    private readonly FixedYouTubeSettings _settings = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<IYouTubeClient>();
        services.AddScoped<IYouTubeClient>(_ => _client);
        services.RemoveAll<IYouTubeSettings>();
        services.AddSingleton<IYouTubeSettings>(_settings);
    };

    private sealed record Arranged(Guid ProjectId, Guid ItemId);

    [SetUp]
    public void Reset()
    {
        _client = new FaultingYouTubeClient();
        _settings.Client = new YouTubeClientSettings("client-id", "client-secret");
    }

    // A project and an item of its own, with a channel connected since Connected.
    private async Task<Arranged> ArrangeAsync(bool channel = true)
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin));
        var itemId = await new WorkItemBuilder(project.Id).WithType("story").InsertAsync(database);
        if (channel)
        {
            await ConnectAsync(database, project.Id, "UC-one", "First channel", Connected);
        }

        return new Arranged(project.Id, itemId);
    }

    private async Task ConnectAsync(
        NpgsqlConnection database, Guid projectId, string channelId, string title, DateTimeOffset createdAt, DateTimeOffset? archivedAt = null)
    {
        var issued = await _client.Inner.ExchangeCodeAsync(_settings.Client!, "code", "https://x.test/cb", CancellationToken.None);
        var stored = Host.Services.GetRequiredService<IntegrationTokens>().Protect(issued.RefreshToken);
        await PublishedVideoRows.InsertChannelAsync(database, projectId, channelId, title, stored, createdAt, archivedAt);
    }

    // YouTube ids are unique across the fixture's database.
    private static string NewId() => $"yt-{Guid.NewGuid():N}";

    private async Task<IReadOnlyList<PublishedVideo>> ListAsync(Guid itemId)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPublishedVideos>().ListAsync(itemId);
    }

    private async Task<PublishedVideo> PickAsync(Guid itemId, string? video)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPublishedVideos>().PickAsync(itemId, video);
    }

    private async Task<string> OpenAsync(Guid projectId)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IYouTubeAccess>().OpenAsync(projectId);
    }

    [Test]
    public async Task List_WhenTheAttachmentWasReplacedOrRemoved_ShouldStillListTheVideo()
    {
        var arranged = await ArrangeAsync();
        var (replaced, removed, kept) = (NewId(), NewId(), NewId());
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: replaced, publishedAt: Earlier, attached: PublishedVideoRows.Attached.Archived);
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: removed, publishedAt: Earlier.AddDays(1), attached: PublishedVideoRows.Attached.None);
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: kept, publishedAt: Later);

        var videos = await ListAsync(arranged.ItemId);

        videos.Select(v => (v.YouTubeVideoId, v.FileKept)).ShouldBe([(kept, true), (removed, false), (replaced, false)]);
    }

    [Test]
    public async Task List_WhenTheItemHasADemoAndAReplacedDemo_ShouldListBothNewestFirst()
    {
        var arranged = await ArrangeAsync();
        var (current, old) = (NewId(), NewId());
        await using var database = await OpenDatabaseAsync();
        var sprintName = $"Sprint {Guid.NewGuid():N}";
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(
            database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: current, privacy: "public", publishedAt: Later, sprintName: sprintName);
        var replacedRow = await PublishedVideoRows.InsertReplacedDemoAsync(database, sprintId, arranged.ItemId, old, privacy: "private", publishedAt: Earlier);
        var projectName = await database.ExecuteScalarAsync<string>("SELECT name FROM project WHERE id = @ProjectId", new { arranged.ProjectId });
        var title = $"{projectName}: {sprintName} demo";

        var videos = await ListAsync(arranged.ItemId);

        videos.ShouldBe(
        [
            new PublishedVideo(sprintId, PublishedVideoSource.SprintDemo, arranged.ProjectId, arranged.ItemId, sprintId, title, "sprint-demo.mp4",
                current, YouTubeVisibility.Public, Later, true, "First channel", true),
            new PublishedVideo(replacedRow, PublishedVideoSource.ReplacedSprintDemo, arranged.ProjectId, arranged.ItemId, sprintId, title, "sprint-demo.mp4",
                old, YouTubeVisibility.Private, Earlier, false, "First channel", true),
        ]);
    }

    [Test]
    public async Task PublishedVideos_WhenFeatureDemoWasReplaced_ShouldListBoth()
    {
        var arranged = await ArrangeAsync();
        var (current, old) = (NewId(), NewId());
        await using var database = await OpenDatabaseAsync();
        var feature = await FeatureDemoRows.ReadyAsync(database, await FeatureDemoRows.FinishedFeatureAsync(database, arranged.ProjectId));
        await database.ExecuteAsync(
            "UPDATE feature_demo SET youtube_state = 'published', youtube_video_id = @current, youtube_privacy = 'public', youtube_attempted_at = @Later WHERE feature_id = @FeatureId",
            new { current, Later, feature.FeatureId });
        await FeatureDemoRows.ReplacedVideoAsync(database, feature, old);
        await database.ExecuteAsync("UPDATE feature_demo_replaced_video SET published_at = @Earlier WHERE youtube_video_id = @old", new { Earlier, old });
        var replacedRow = await database.ExecuteScalarAsync<Guid>("SELECT id FROM feature_demo_replaced_video WHERE youtube_video_id = @old", new { old });
        var projectName = await database.ExecuteScalarAsync<string>("SELECT name FROM project WHERE id = @ProjectId", new { arranged.ProjectId });
        var title = $"{projectName}: Guest checkout demo";

        var videos = await ListAsync(feature.ItemId!.Value);

        videos.ShouldBe(
        [
            new PublishedVideo(feature.FeatureId, PublishedVideoSource.FeatureDemo, arranged.ProjectId, feature.ItemId.Value, null, title, "feature-demo.mp4",
                current, YouTubeVisibility.Public, Later, true, "First channel", true, feature.FeatureId),
            new PublishedVideo(replacedRow, PublishedVideoSource.ReplacedFeatureDemo, arranged.ProjectId, feature.ItemId.Value, null, title, "feature-demo.mp4",
                old, YouTubeVisibility.Unlisted, Earlier, false, "First channel", true, feature.FeatureId),
        ]);
    }

    [Test]
    public async Task Pick_WhenTheFeatureDemoIsStillBeingSent_ShouldSaySo()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        var feature = await FeatureDemoRows.ReadyAsync(database, await FeatureDemoRows.FinishedFeatureAsync(database, arranged.ProjectId));
        await database.ExecuteAsync(
            "UPDATE feature_demo SET youtube_state = 'pending', youtube_attempted_at = now() WHERE feature_id = @FeatureId", new { feature.FeatureId });

        var refused = await Should.ThrowAsync<ApiException>(() => PickAsync(feature.ItemId!.Value, null));

        refused.Code.ShouldBe("conflict");
    }

    [Test]
    public async Task List_WhenStatesDiffer_ShouldHoldOnlyPublished()
    {
        var arranged = await ArrangeAsync();
        var published = NewId();
        var deletion = new PublishedVideoRows.Deletion(SeedIds.Users.Joel, "Claude Code", Later);
        await using var database = await OpenDatabaseAsync();
        foreach (var state in new[] { "none", "pending", "failed", "deleted" })
        {
            await PublishedVideoRows.InsertItemVideoAsync(
                database, arranged.ItemId, state, NewId(), attached: PublishedVideoRows.Attached.None, deletion: state == "deleted" ? deletion : null);
        }

        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: published);
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(
            database, arranged.ProjectId, arranged.ItemId, "deleted", NewId(), deletion: deletion);
        await PublishedVideoRows.InsertReplacedDemoAsync(database, sprintId, arranged.ItemId, NewId(), "deleted", deletion: deletion);

        var videos = await ListAsync(arranged.ItemId);

        videos.Select(v => v.YouTubeVideoId).ShouldBe([published]);
    }

    [Test]
    public async Task List_WhenAnotherItemHasVideos_ShouldNotListThem()
    {
        var arranged = await ArrangeAsync();
        var other = await ArrangeAsync();
        var mine = NewId();
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: mine);
        await PublishedVideoRows.InsertItemVideoAsync(database, other.ItemId, youTubeVideoId: NewId());
        var (sprintId, demoItem, _) = await PublishedVideoRows.InsertSprintDemoAsync(database, other.ProjectId, youTubeVideoId: NewId());
        await PublishedVideoRows.InsertReplacedDemoAsync(database, sprintId, demoItem, NewId());

        var videos = await ListAsync(arranged.ItemId);

        videos.Select(v => v.YouTubeVideoId).ShouldBe([mine]);
    }

    [TestCase("{id}")]
    [TestCase("  {id}  ")]
    [TestCase("https://www.youtube.com/watch?v={id}")]
    [TestCase("https://youtube.com/watch?t=12&v={id}")]
    [TestCase("youtube.com/watch?v={id}")]
    [TestCase("https://youtu.be/{id}")]
    [TestCase("youtu.be/{id}?si=abc")]
    [TestCase("Cards- the results.mp4")]
    [TestCase("CARDS- THE RESULTS.MP4")]
    public async Task Pick_WhenNamedByIdLinkShortLinkOrFileName_ShouldFindIt(string named)
    {
        var arranged = await ArrangeAsync();
        var wanted = NewId();
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: wanted, publishedAt: Earlier, title: "Cards: the results");
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: NewId(), publishedAt: Later);

        var picked = await PickAsync(arranged.ItemId, named.Replace("{id}", wanted, StringComparison.Ordinal));

        picked.YouTubeVideoId.ShouldBe(wanted);
    }

    [TestCase(null)]
    [TestCase("  ")]
    [TestCase("saved cards.mp4")]
    public async Task Pick_WhenSeveralFit_ShouldBeAmbiguousWithTheirLinks(string? named)
    {
        var arranged = await ArrangeAsync();
        var (older, newer) = (NewId(), NewId());
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: older, publishedAt: Earlier, attached: PublishedVideoRows.Attached.Archived);
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: newer, publishedAt: Later);

        var refused = await Should.ThrowAsync<ApiException>(async () => await PickAsync(arranged.ItemId, named));

        (refused.Code, refused.Field).ShouldBe((ApiErrorCodes.Ambiguous, "video"));
        refused.Candidates.ShouldBe([$"https://www.youtube.com/watch?v={newer}", $"https://www.youtube.com/watch?v={older}"]);
    }

    [TestCase("{id}")]
    [TestCase("https://youtu.be/{id}")]
    [TestCase("https://example.test/watch?v={mine}")]
    public async Task Pick_WhenTheIdIsNotOneOfTheItems_ShouldBeNotFoundOnVideo(string named)
    {
        var arranged = await ArrangeAsync();
        var other = await ArrangeAsync();
        var (mine, theirs) = (NewId(), NewId());
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: mine);
        await PublishedVideoRows.InsertItemVideoAsync(database, other.ItemId, youTubeVideoId: theirs);

        var refused = await Should.ThrowAsync<ApiException>(async () => await PickAsync(
            arranged.ItemId, named.Replace("{id}", theirs, StringComparison.Ordinal).Replace("{mine}", mine, StringComparison.Ordinal)));

        (refused.Code, refused.Field).ShouldBe((ApiErrorCodes.NotFound, "video"));
    }

    [Test]
    public async Task Pick_WhenTheItemHasNoVideo_ShouldBeNotFound()
    {
        var arranged = await ArrangeAsync();

        var refused = await Should.ThrowAsync<ApiException>(async () => await PickAsync(arranged.ItemId, null));

        (refused.Code, refused.Field).ShouldBe((ApiErrorCodes.NotFound, null));
    }

    [TestCase(false, null)]
    [TestCase(false, "something else")]
    [TestCase(true, null)]
    public async Task Pick_WhenTheOnlyVideoIsStillBeingSent_ShouldBeConflict(bool demo, string? named)
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        if (demo)
        {
            await PublishedVideoRows.InsertSprintDemoAsync(database, arranged.ProjectId, arranged.ItemId, "pending", privacy: null);
        }
        else
        {
            await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, "pending", privacy: null);
        }

        var refused = await Should.ThrowAsync<ApiException>(async () => await PickAsync(arranged.ItemId, named));

        refused.Code.ShouldBe(ApiErrorCodes.Conflict);
        refused.Message.ShouldContain("still being sent");
    }

    [Test]
    public async Task Pick_WhenPublishedToAnotherChannel_ShouldBeConflictNamingIt()
    {
        var arranged = await ArrangeAsync(channel: false);
        await using var database = await OpenDatabaseAsync();
        await ConnectAsync(database, arranged.ProjectId, "UC-old", "Old channel", Connected, archivedAt: Earlier.AddDays(1));
        await ConnectAsync(database, arranged.ProjectId, "UC-new", "New channel", Earlier.AddDays(1));
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: NewId(), publishedAt: Earlier);

        var refused = await Should.ThrowAsync<ApiException>(async () => await PickAsync(arranged.ItemId, null));

        refused.Code.ShouldBe(ApiErrorCodes.Conflict);
        refused.Message.ShouldContain("\"Old channel\"");
        refused.Message.ShouldContain("YouTube Studio");
    }

    [Test]
    public async Task Pick_WhenTheChannelItWentToIsNotKnown_ShouldBeConflict()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: NewId(), publishedAt: Connected.AddDays(-1));

        var refused = await Should.ThrowAsync<ApiException>(async () => await PickAsync(arranged.ItemId, null));

        refused.Code.ShouldBe(ApiErrorCodes.Conflict);
        refused.Message.ShouldBe("ShipLean can't tell which YouTube channel the video was published to. Use YouTube Studio.");
    }

    [Test]
    public async Task Pick_WhenTheChannelIsNotConnectedYet_ShouldBeConflict()
    {
        var arranged = await ArrangeAsync();
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: NewId(), publishedAt: Earlier);
        // A connected channel whose visibility check later failed goes back to pending.
        await database.ExecuteAsync("UPDATE project_youtube_channel SET status = 'pending' WHERE project_id = @ProjectId", new { arranged.ProjectId });

        var refused = await Should.ThrowAsync<ApiException>(async () => await PickAsync(arranged.ItemId, null));

        refused.Code.ShouldBe(ApiErrorCodes.Conflict);
        refused.Message.ShouldContain("\"First channel\"");
    }

    [Test]
    public async Task Pick_WhenTheSameChannelWasConnectedAgain_ShouldFindIt()
    {
        var arranged = await ArrangeAsync(channel: false);
        var videoId = NewId();
        await using var database = await OpenDatabaseAsync();
        await ConnectAsync(database, arranged.ProjectId, "UC-one", "First channel", Connected, archivedAt: Earlier.AddDays(1));
        await ConnectAsync(database, arranged.ProjectId, "UC-one", "First channel, renamed", Later);
        await PublishedVideoRows.InsertItemVideoAsync(database, arranged.ItemId, youTubeVideoId: videoId, publishedAt: Earlier);

        var picked = await PickAsync(arranged.ItemId, null);

        (picked.YouTubeVideoId, picked.ChannelTitle, picked.OnConnectedChannel).ShouldBe((videoId, "First channel", true));
    }

    [Test]
    public async Task Open_WhenTheChannelIsConnected_ShouldGiveAnAccessToken()
    {
        var arranged = await ArrangeAsync();

        (await OpenAsync(arranged.ProjectId)).ShouldStartWith("access-");
    }

    [Test]
    public async Task Open_WhenNoChannelIsConnected_ShouldBeConflict()
    {
        var arranged = await ArrangeAsync(channel: false);

        var refused = await Should.ThrowAsync<ApiException>(async () => await OpenAsync(arranged.ProjectId));

        refused.Code.ShouldBe(ApiErrorCodes.Conflict);
        refused.Message.ShouldContain("no connected YouTube channel");
    }

    [Test]
    public async Task Open_WhenYouTubeIsOff_ShouldBeNotFound()
    {
        var arranged = await ArrangeAsync();
        _settings.Client = null;

        var refused = await Should.ThrowAsync<ApiException>(async () => await OpenAsync(arranged.ProjectId));

        refused.Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Open_WhenGoogleRefusesTheToken_ShouldBeConflictWithoutTheToken()
    {
        var arranged = await ArrangeAsync(channel: false);
        const string unknown = "refresh-google-does-not-know";
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertChannelAsync(
            database, arranged.ProjectId, "UC-one", "First channel", Host.Services.GetRequiredService<IntegrationTokens>().Protect(unknown), Connected);

        var refused = await Should.ThrowAsync<ApiException>(async () => await OpenAsync(arranged.ProjectId));

        refused.Code.ShouldBe(ApiErrorCodes.Conflict);
        refused.Message.ShouldBe("Access to the YouTube channel was removed. Connect it again.");
        refused.Message.ShouldNotContain(unknown);
    }
}
