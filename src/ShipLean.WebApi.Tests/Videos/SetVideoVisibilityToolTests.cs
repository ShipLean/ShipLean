using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ShipLean.Application.Integrations;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Videos;

// set_video_visibility over /mcp, the real services and the database, with the fake YouTube client. It shows what ShipLean does when YouTube answers as the
// fake is told to, not that Google answers so.
[TestFixture]
public class SetVideoVisibilityToolTests : McpFixture
{
    private const string Tool = "set_video_visibility";
    private const string Unsure = "YouTube may have made the change anyway. Run set_video_visibility again to make sure.";
    private static readonly DateTimeOffset Connected = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    // One fake for the fixture: the database keeps every test's rows, and a new fake would hand out the same video ids again.
    private readonly FaultingYouTubeClient _client = new();
    private readonly FixedYouTubeSettings _settings = new();

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices
    {
        get
        {
            var mcp = base.ConfigureTestServices;
            return services =>
            {
                mcp?.Invoke(services);
                services.RemoveAll<IYouTubeClient>();
                services.AddScoped<IYouTubeClient>(_ => _client);
                services.RemoveAll<IYouTubeSettings>();
                services.AddSingleton<IYouTubeSettings>(_settings);
            };
        }
    }

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private IReadOnlyList<UsageEvent> Changes => [.. Usage.Events.Where(e => e.Name == UsageEventNames.ItemVideoYouTubeVisibilityChanged)];

    [SetUp]
    public void Reset()
    {
        _client.SetPrivacyThrows = null;
        _client.Inner.ForcedVisibility = null;
        _settings.Client = new YouTubeClientSettings("client-id", "client-secret");
        Usage.Clear();
    }

    private sealed record Arranged(Guid ProjectId, Guid ItemId, string Key);

    // A project with Joel as admin and Priya as member, an item of it, and a channel (unless not wanted).
    private async Task<Arranged> ArrangeAsync(bool channel = true)
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
        var itemId = await new WorkItemBuilder(project.Id).WithType("story").InsertAsync(database);
        var key = await database.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @itemId", new { itemId });
        if (channel)
        {
            var issued = await _client.Inner.ExchangeCodeAsync(_settings.Client!, "code", "https://x.test/cb", CancellationToken.None);
            var stored = Host.Services.GetRequiredService<IntegrationTokens>().Protect(issued.RefreshToken);
            await PublishedVideoRows.InsertChannelAsync(database, project.Id, "UC-fake-channel", "Fake channel", stored, Connected);
        }

        return new Arranged(project.Id, itemId, key!);
    }

    // A video on the fake channel, as a publisher's send leaves one.
    private async Task<string> UploadAsync(YouTubeVisibility visibility = YouTubeVisibility.Unlisted)
    {
        using var content = new MemoryStream([1]);
        return await _client.Inner.UploadAsync("token", new YouTubeUpload("Saved cards", "", visibility, "video/mp4"), content, 1, CancellationToken.None);
    }

    private async Task<string> ArrangeItemVideoAsync(Guid itemId, YouTubeVisibility visibility = YouTubeVisibility.Unlisted)
    {
        var videoId = await UploadAsync(visibility);
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertItemVideoAsync(database, itemId, youTubeVideoId: videoId, privacy: Wire(visibility));
        return videoId;
    }

    // The item's sprint demo and a video it replaced, both unlisted.
    private async Task<(string Current, string Old)> ArrangeDemoAsync(Arranged arranged)
    {
        var current = await UploadAsync();
        var old = await UploadAsync();
        await using var database = await OpenDatabaseAsync();
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: current);
        await PublishedVideoRows.InsertReplacedDemoAsync(database, sprintId, arranged.ItemId, old, publishedAt: Connected.AddDays(1));
        return (current, old);
    }

    private static string Wire(YouTubeVisibility visibility) => visibility.ToString().ToLowerInvariant();

    // What ShipLean has on record for the video, wherever it is recorded.
    private async Task<string?> RecordedAsync(string videoId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<string?>(
            """
            SELECT youtube_privacy FROM item_video WHERE youtube_video_id = @videoId
            UNION ALL SELECT demo_youtube_privacy FROM sprint WHERE demo_youtube_video_id = @videoId
            UNION ALL SELECT youtube_privacy FROM sprint_demo_replaced_video WHERE youtube_video_id = @videoId
            """,
            new { videoId });
    }

    private async Task<McpReply> CallAsync(Arranged arranged, string visibility, string? video = null, TestUser? user = null, string? plan = null)
    {
        var json = new JsonObject { ["key"] = arranged.Key, ["visibility"] = visibility };
        if (video is not null)
        {
            json["video"] = video;
        }

        if (plan is not null)
        {
            json["plan"] = plan;
        }

        return await CallToolAsync(await TokenAsync(user ?? TestUser.Joel, ReadWritePlan), Tool, json.ToJsonString());
    }

    private async Task<JsonElement> PreviewAsync(Arranged arranged, string visibility, string? video = null)
    {
        var reply = await CallAsync(arranged, visibility, video);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    // Preview then apply, as an agent does; returns the applied reply.
    private async Task<McpReply> ApplyAsync(Arranged arranged, string visibility, string? video = null)
    {
        var preview = await PreviewAsync(arranged, visibility, video);
        return await CallAsync(arranged, visibility, video, plan: preview.GetProperty("plan").GetString());
    }

    private static (string Code, string? Field, string Message) Error(McpReply reply)
    {
        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.TryGetProperty("field", out var field) ? field.GetString() : null, error.GetProperty("message").GetString()!);
    }

    [TestCase("public", "Public: anyone can find and watch it.")]
    [TestCase("unlisted", "Unlisted: anyone with the link can watch it.")]
    [TestCase("private", "Private: only the channel's owner can watch it. If the video is scheduled in YouTube Studio, the schedule is removed.")]
    public async Task SetVisibility_WhenPreviewed_ShouldSayWhoCouldWatchAndChangeNothing(string visibility, string meaning)
    {
        var arranged = await ArrangeAsync();
        var videoId = await ArrangeItemVideoAsync(arranged.ItemId);

        var reply = await CallAsync(arranged, visibility);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var result = reply.Structured();
        result.GetProperty("applied").GetBoolean().ShouldBeFalse();
        result.GetProperty("title").GetString().ShouldBe("Saved cards");
        result.GetProperty("youtube_url").GetString().ShouldBe($"https://www.youtube.com/watch?v={videoId}");
        result.GetProperty("file_name").GetString().ShouldBe("Saved cards.mp4");
        result.GetProperty("visibility_before").GetString().ShouldBe("unlisted");
        result.GetProperty("visibility").GetString().ShouldBe(visibility);
        var text = reply.ResultText();
        text.ShouldContain($"https://www.youtube.com/watch?v={videoId}");
        text.ShouldContain($"on record as unlisted; it would be {visibility}. {meaning}");
        text.ShouldNotContain("Demo tab");
        _client.Inner.VisibilityOf(videoId).ShouldBe(YouTubeVisibility.Unlisted);
        (await RecordedAsync(videoId)).ShouldBe("unlisted");
        Changes.ShouldBeEmpty();
    }

    [Test]
    public async Task SetVisibility_WhenApplied_ShouldChangeItOnYouTubeAndRecordIt()
    {
        var arranged = await ArrangeAsync();
        var videoId = await ArrangeItemVideoAsync(arranged.ItemId);

        var reply = await ApplyAsync(arranged, "private");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("applied").GetBoolean().ShouldBeTrue();
        reply.Structured().GetProperty("visibility_before").GetString().ShouldBe("unlisted");
        reply.Structured().GetProperty("visibility").GetString().ShouldBe("private");
        _client.Inner.VisibilityOf(videoId).ShouldBe(YouTubeVisibility.Private);
        (await RecordedAsync(videoId)).ShouldBe("private");
        await using var database = await OpenDatabaseAsync();
        (await database.ExecuteScalarAsync<string?>("SELECT visibility FROM item_video WHERE youtube_video_id = @videoId", new { videoId })).ShouldBeNull();
    }

    [Test]
    public async Task SetVisibility_WhenYouTubeGivesAnother_ShouldRecordAndReportYouTubes()
    {
        var arranged = await ArrangeAsync();
        var videoId = await ArrangeItemVideoAsync(arranged.ItemId, YouTubeVisibility.Private);
        _client.Inner.ForcedVisibility = YouTubeVisibility.Unlisted;

        var reply = await ApplyAsync(arranged, "public");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        reply.Structured().GetProperty("visibility").GetString().ShouldBe("unlisted");
        reply.ResultText().ShouldContain("the visibility unlisted, not the public you asked for");
        (await RecordedAsync(videoId)).ShouldBe("unlisted");
    }

    [Test]
    public async Task SetVisibility_WhenItIsASprintDemo_ShouldChangeTheSprintsVideo()
    {
        var arranged = await ArrangeAsync();
        var (current, old) = await ArrangeDemoAsync(arranged);
        (await CallAsync(arranged, "private", current)).ResultText()
            .ShouldContain("A private demo no longer plays from YouTube on the Demo tab: the file ShipLean kept plays instead.");

        var reply = await ApplyAsync(arranged, "private", current);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        _client.Inner.VisibilityOf(current).ShouldBe(YouTubeVisibility.Private);
        (await RecordedAsync(current)).ShouldBe("private");
        (await RecordedAsync(old)).ShouldBe("unlisted");
    }

    [Test]
    public async Task SetVisibility_WhenItIsAReplacedDemo_ShouldLeaveTheCurrentOneAlone()
    {
        var arranged = await ArrangeAsync();
        var (current, old) = await ArrangeDemoAsync(arranged);
        (await CallAsync(arranged, "private", old)).ResultText().ShouldNotContain("Demo tab");

        var reply = await ApplyAsync(arranged, "private", old);

        reply.IsToolError().ShouldBeFalse(reply.Body);
        _client.Inner.VisibilityOf(old).ShouldBe(YouTubeVisibility.Private);
        (await RecordedAsync(old)).ShouldBe("private");
        _client.Inner.VisibilityOf(current).ShouldBe(YouTubeVisibility.Unlisted);
        (await RecordedAsync(current)).ShouldBe("unlisted");
    }

    [Test]
    public async Task SetVisibility_WhenTheVideoIsGoneFromYouTube_ShouldPointToDeleteVideo()
    {
        var arranged = await ArrangeAsync();
        var videoId = await ArrangeItemVideoAsync(arranged.ItemId);
        _client.Inner.Forget(videoId);

        var error = Error(await ApplyAsync(arranged, "private"));

        error.Code.ShouldBe("conflict");
        error.Message.ShouldContain("no longer on YouTube");
        error.Message.ShouldContain("delete_video");
        error.Message.ShouldNotContain(Unsure);
        (await RecordedAsync(videoId)).ShouldBe("unlisted");
    }

    [TestCase(YouTubeFailureKind.Quota)]
    [TestCase(YouTubeFailureKind.Rejected)]
    [TestCase(YouTubeFailureKind.Revoked)]
    [TestCase(YouTubeFailureKind.Network)]
    public async Task SetVisibility_WhenYouTubeFails_ShouldBeConflictAndKeepTheRecord(YouTubeFailureKind kind)
    {
        var arranged = await ArrangeAsync();
        var videoId = await ArrangeItemVideoAsync(arranged.ItemId);
        _client.SetPrivacyThrows = new YouTubeFailureException(kind, $"YouTube said {kind}.");

        var error = Error(await ApplyAsync(arranged, "private"));

        error.Code.ShouldBe("conflict");
        error.Message.ShouldBe($"YouTube said {kind}. {Unsure}");
        (await RecordedAsync(videoId)).ShouldBe("unlisted");
    }

    [Test]
    public async Task SetVisibility_WhenTheWordIsUnknown_ShouldNameTheField()
    {
        var arranged = await ArrangeAsync();
        await ArrangeItemVideoAsync(arranged.ItemId);

        var error = Error(await CallAsync(arranged, "hidden"));

        (error.Code, error.Field).ShouldBe(("validation", "visibility"));
    }

    [Test]
    public async Task SetVisibility_WhenItIsWhatIsOnRecord_ShouldStillAskYouTube()
    {
        var arranged = await ArrangeAsync();
        var videoId = await ArrangeItemVideoAsync(arranged.ItemId);
        // Someone made it public in YouTube Studio; ShipLean still has it as unlisted.
        await _client.Inner.SetPrivacyAsync("token", videoId, YouTubeVisibility.Public, CancellationToken.None);

        var reply = await ApplyAsync(arranged, "unlisted");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        _client.Inner.VisibilityOf(videoId).ShouldBe(YouTubeVisibility.Unlisted);
    }

    [Test]
    public async Task SetVisibility_WhenTheIdBelongsToAnotherItem_ShouldBeNotFoundAndChangeNothing()
    {
        var arranged = await ArrangeAsync();
        await ArrangeItemVideoAsync(arranged.ItemId);
        var other = await ArrangeAsync();
        var theirs = await ArrangeItemVideoAsync(other.ItemId);

        var error = Error(await CallAsync(arranged, "private", theirs));

        (error.Code, error.Field).ShouldBe(("not_found", "video"));
        _client.Inner.VisibilityOf(theirs).ShouldBe(YouTubeVisibility.Unlisted);
        (await RecordedAsync(theirs)).ShouldBe("unlisted");
    }

    [TestCase(true, "not_found")]
    [TestCase(false, "conflict")]
    public async Task SetVisibility_WhenYouTubeIsOffOrNotConnected_ShouldRefuseThePreview(bool off, string code)
    {
        var arranged = await ArrangeAsync(channel: off);
        await ArrangeItemVideoAsync(arranged.ItemId);
        if (off)
        {
            _settings.Client = null;
        }

        var error = Error(await CallAsync(arranged, "private"));

        error.Code.ShouldBe(code);
        error.Message.ShouldContain(off ? "not set up" : "no connected YouTube channel");
    }

    [Test]
    public async Task SetVisibility_WhenAMemberIsNotAnAdmin_ShouldRefusePreviewAndApply()
    {
        var arranged = await ArrangeAsync();
        var videoId = await ArrangeItemVideoAsync(arranged.ItemId);
        var plan = (await PreviewAsync(arranged, "private")).GetProperty("plan").GetString();

        var preview = Error(await CallAsync(arranged, "private", user: TestUser.Priya));
        var applied = Error(await CallAsync(arranged, "private", user: TestUser.Priya, plan: plan));

        preview.Code.ShouldBe("forbidden");
        applied.Code.ShouldBe("forbidden");
        _client.Inner.VisibilityOf(videoId).ShouldBe(YouTubeVisibility.Unlisted);
        (await RecordedAsync(videoId)).ShouldBe("unlisted");
    }

    [Test]
    public async Task SetVisibility_WhenNotAMember_ShouldNotFindTheItem()
    {
        var arranged = await ArrangeAsync();
        var videoId = await ArrangeItemVideoAsync(arranged.ItemId);
        await using var database = await OpenDatabaseAsync();
        var theirs = await ArrangedProject.CreateAsync(database, (SeedIds.Users.Priya, ProjectRole.Admin));
        var itemId = await new WorkItemBuilder(theirs.Id).WithType("story").InsertAsync(database);
        var key = await database.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @itemId", new { itemId });

        var error = Error(await CallAsync(arranged with { Key = key! }, "private"));

        error.Code.ShouldBe("not_found");
        _client.Inner.VisibilityOf(videoId).ShouldBe(YouTubeVisibility.Unlisted);
    }

    [Test]
    public async Task SetVisibility_WhenTheVisibilityDiffersFromThePreview_ShouldRefuse()
    {
        var arranged = await ArrangeAsync();
        var videoId = await ArrangeItemVideoAsync(arranged.ItemId);
        var plan = (await PreviewAsync(arranged, "private")).GetProperty("plan").GetString();

        var error = Error(await CallAsync(arranged, "public", plan: plan));

        (error.Code, error.Field).ShouldBe(("validation", "plan"));
        _client.Inner.VisibilityOf(videoId).ShouldBe(YouTubeVisibility.Unlisted);
    }

    [Test]
    public async Task SetVisibility_WhenTheDemoWasRemadeSinceThePreview_ShouldRefuseThePlanAndNotCallYouTube()
    {
        var arranged = await ArrangeAsync();
        var (old, remade) = (await UploadAsync(), await UploadAsync());
        await using var database = await OpenDatabaseAsync();
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: old);
        var plan = (await PreviewAsync(arranged, "public")).GetProperty("plan").GetString();
        // The old video is deleted too, so the new one is the only one the apply can pick without being told which.
        await PublishedVideoRows.InsertReplacedDemoAsync(
            database, sprintId, arranged.ItemId, old, "deleted", deletion: new PublishedVideoRows.Deletion(SeedIds.Users.Joel, null, Connected.AddDays(1)));
        await database.ExecuteAsync("UPDATE sprint SET demo_youtube_video_id = @remade WHERE id = @sprintId", new { remade, sprintId });

        var error = Error(await CallAsync(arranged, "public", plan: plan));

        (error.Code, error.Field).ShouldBe(("validation", "plan"));
        _client.Inner.VisibilityOf(remade).ShouldBe(YouTubeVisibility.Unlisted);
        Changes.ShouldBeEmpty();
    }

    [Test]
    public async Task SetVisibility_WhenItFailsUnexpectedly_ShouldTrackAnInternalError()
    {
        var arranged = await ArrangeAsync();
        var videoId = await ArrangeItemVideoAsync(arranged.ItemId);
        // Not a YouTube failure or an ApiException, as a database error while recording the change would not be.
        _client.SetPrivacyThrows = new InvalidOperationException("Broken.");

        var reply = await ApplyAsync(arranged, "private", videoId);

        reply.IsToolError().ShouldBeTrue(reply.Body);
        var tracked = Changes.ShouldHaveSingleItem();
        tracked.Outcome.ShouldBe(UsageOutcome.Error);
        tracked.ErrorCode.ShouldBe(ApiErrorCodes.Internal);
    }

    [TestCase("item", "itemVideo", false)]
    [TestCase("demo", "sprintDemo", false)]
    [TestCase("replaced", "sprintDemo", false)]
    [TestCase("item", "itemVideo", true)]
    public async Task SetVisibility_WhenApplied_ShouldTrackOneEventWithItsKind(string which, string kind, bool fails)
    {
        var arranged = await ArrangeAsync();
        var videoId = which == "item" ? await ArrangeItemVideoAsync(arranged.ItemId) : null;
        if (videoId is null)
        {
            var (current, old) = await ArrangeDemoAsync(arranged);
            videoId = which == "demo" ? current : old;
        }

        _client.SetPrivacyThrows = fails ? new YouTubeFailureException(YouTubeFailureKind.Network, "No answer.") : null;

        await ApplyAsync(arranged, "private", videoId);

        var tracked = Changes.ShouldHaveSingleItem();
        tracked.Surface.ShouldBe(UsageSurface.Mcp);
        tracked.ProjectId.ShouldBe(arranged.ProjectId);
        tracked.Source.ShouldBe("tool:set_video_visibility");
        tracked.Outcome.ShouldBe(fails ? UsageOutcome.Error : UsageOutcome.Ok);
        tracked.ErrorCode.ShouldBe(fails ? "conflict" : null);
        tracked.Properties[UsageProps.VideoKind].ShouldBe(kind);
    }
}
