using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Integrations;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Identity;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Videos;

// delete_video over /mcp, the real services and the database, with the fake YouTube client. It shows what ShipLean does when YouTube answers as the fake is
// told to, not that Google answers so.
[TestFixture]
public class DeleteVideoToolTests : McpFixture
{
    private const string Tool = "delete_video";
    private static readonly DateTimeOffset Connected = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    // One client for the fixture, so the fake's video ids stay unique in the fixture's database.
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

    [SetUp]
    public void Reset()
    {
        _client.DeleteThrows = null;
        _settings.Client = new YouTubeClientSettings("client-id", "client-secret");
        Usage.Clear();
    }

    private sealed record Arranged(Guid ProjectId, Guid ItemId, string Key);

    private sealed record Row(string State, DateTime? DeletedAt, Guid? DeletedBy, string? DeletedAgent);

    // A project with Joel as admin and Priya as member, an item, and a channel (unless none is asked for).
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

    // A video on the fake channel.
    private async Task<string> OnYouTubeAsync()
    {
        using var content = new MemoryStream([1]);
        return await _client.Inner.UploadAsync(
            "access", new YouTubeUpload("Saved cards", string.Empty, YouTubeVisibility.Unlisted, "video/mp4"), content, 1, CancellationToken.None);
    }

    private async Task<(Guid RowId, string VideoId)> ItemVideoAsync(
        Arranged arranged, PublishedVideoRows.Attached attached = PublishedVideoRows.Attached.Live, Guid? itemId = null, DateTimeOffset? publishedAt = null)
    {
        var videoId = await OnYouTubeAsync();
        await using var database = await OpenDatabaseAsync();
        var (rowId, _) = await PublishedVideoRows.InsertItemVideoAsync(database, itemId ?? arranged.ItemId, youTubeVideoId: videoId, publishedAt: publishedAt, attached: attached);
        return (rowId, videoId);
    }

    private static string Link(string videoId) => $"https://www.youtube.com/watch?v={videoId}";

    private static string Naming(string videoId) => JsonSerializer.Serialize(new { video = Link(videoId) });

    private async Task<McpReply> CallAsync(Arranged arranged, string arguments = "{}", TestUser? user = null, string? plan = null)
    {
        var json = JsonNode.Parse(arguments)!.AsObject();
        json["key"] = arranged.Key;
        if (plan is not null)
        {
            json["plan"] = plan;
        }

        return await CallToolAsync(await TokenAsync(user ?? TestUser.Joel, ReadWritePlan), Tool, json.ToJsonString());
    }

    private async Task<JsonElement> OkAsync(Arranged arranged, string arguments = "{}", string? plan = null)
    {
        var reply = await CallAsync(arranged, arguments, plan: plan);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    private async Task<string> PlanAsync(Arranged arranged, string arguments = "{}")
        => (await OkAsync(arranged, arguments)).GetProperty("plan").GetString()!;

    private static (string Code, string? Field, string Message) Error(McpReply reply)
    {
        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.TryGetProperty("field", out var field) ? field.GetString() : null, error.GetProperty("message").GetString()!);
    }

    private async Task<Row> RowAsync(string sql, Guid id)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.QuerySingleAsync<Row>(sql, new { id });
    }

    private Task<Row> ItemRowAsync(Guid rowId) => RowAsync(
        "SELECT youtube_state AS State, youtube_deleted_at AS DeletedAt, youtube_deleted_by AS DeletedBy, youtube_deleted_agent AS DeletedAgent FROM item_video WHERE id = @id",
        rowId);

    private Task<Row> SprintRowAsync(Guid sprintId) => RowAsync(
        "SELECT demo_youtube_state AS State, demo_youtube_deleted_at AS DeletedAt, demo_youtube_deleted_by AS DeletedBy, demo_youtube_deleted_agent AS DeletedAgent FROM sprint WHERE id = @id",
        sprintId);

    private Task<Row> ReplacedRowAsync(Guid rowId) => RowAsync(
        "SELECT youtube_state AS State, youtube_deleted_at AS DeletedAt, youtube_deleted_by AS DeletedBy, youtube_deleted_agent AS DeletedAgent FROM sprint_demo_replaced_video WHERE id = @id",
        rowId);

    [Test]
    public async Task Delete_WhenPreviewed_ShouldSayItCannotBeUndoneAndDeleteNothing()
    {
        var arranged = await ArrangeAsync();
        var (rowId, videoId) = await ItemVideoAsync(arranged, publishedAt: new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.Zero));

        var reply = await CallAsync(arranged);

        var text = reply.ResultText();
        text.ShouldContain("YouTube can't undo a delete");
        text.ShouldContain("views, comments and link are lost");
        text.ShouldContain("Saved cards");
        text.ShouldContain(videoId);
        text.ShouldContain("unlisted: anyone with the link can watch it");
        text.ShouldContain("It was published on Mon 2 Mar 2026.");
        text.ShouldContain("The MP4 stays on the item");
        text.ShouldContain("set_video_visibility with private");
        text.ShouldNotContain("This is ");
        var result = reply.Structured();
        result.GetProperty("applied").GetBoolean().ShouldBeFalse();
        result.GetProperty("youtube_url").GetString().ShouldBe(Link(videoId));
        result.GetProperty("file_kept").GetBoolean().ShouldBeTrue();
        _client.Inner.Deletes.ShouldNotContain(videoId);
        (await ItemRowAsync(rowId)).State.ShouldBe("published");
    }

    [Test]
    public async Task DeleteVideo_WhenTheViewerIsInAnotherZone_ShouldGiveTheirDay()
    {
        var arranged = await ArrangeAsync();
        // 01:30 on Monday in Bangkok, still Sunday in UTC.
        await ItemVideoAsync(arranged, publishedAt: new DateTimeOffset(2026, 3, 1, 18, 30, 0, TimeSpan.Zero));
        await ViewerZoneArrange.SetAsync(Api, TestUser.Joel, ViewerZoneTestData.BangkokId);

        var reply = await CallAsync(arranged);

        reply.ResultText().ShouldContain("It was published on Mon 2 Mar 2026.");
        reply.Structured().GetProperty("published_at").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2026, 3, 1, 18, 30, 0, TimeSpan.Zero));
    }

    [Test]
    public async Task Delete_WhenApplied_ShouldDeleteItOnYouTubeAndRecordWhoAndWhen()
    {
        var arranged = await ArrangeAsync();
        var (rowId, videoId) = await ItemVideoAsync(arranged);
        var before = TimeProvider.System.GetUtcNow().UtcDateTime.AddSeconds(-1);

        var result = await OkAsync(arranged, plan: await PlanAsync(arranged));

        result.GetProperty("applied").GetBoolean().ShouldBeTrue();
        result.GetProperty("was_already_gone").GetBoolean().ShouldBeFalse();
        _client.Inner.Deletes.ShouldContain(videoId);
        var row = await ItemRowAsync(rowId);
        row.State.ShouldBe("deleted");
        row.DeletedBy.ShouldBe(SeedIds.Users.Joel);
        row.DeletedAt.ShouldNotBeNull().ShouldBeGreaterThan(before);
        row.DeletedAgent.ShouldNotBeNullOrWhiteSpace();
    }

    [Test]
    public async Task Delete_WhenTheVideoWasPublishedAgainUnderTheSameTitle_ShouldDeleteTheOldOneAndKeepTheNew()
    {
        var arranged = await ArrangeAsync();
        var (oldRow, oldId) = await ItemVideoAsync(arranged, PublishedVideoRows.Attached.Archived);
        var (newRow, newId) = await ItemVideoAsync(arranged);

        await OkAsync(arranged, Naming(oldId), await PlanAsync(arranged, Naming(oldId)));

        _client.Inner.VisibilityOf(oldId).ShouldBeNull();
        _client.Inner.VisibilityOf(newId).ShouldNotBeNull();
        (await ItemRowAsync(oldRow)).State.ShouldBe("deleted");
        (await ItemRowAsync(newRow)).State.ShouldBe("published");
    }

    [Test]
    public async Task Delete_WhenTheFileIsNoLongerAttached_ShouldSaySoInThePreview()
    {
        var arranged = await ArrangeAsync();
        await ItemVideoAsync(arranged, PublishedVideoRows.Attached.None);

        var reply = await CallAsync(arranged);

        reply.ResultText().ShouldContain("no longer attached here, so this copy can't be published again");
        reply.Structured().GetProperty("file_kept").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task Delete_WhenYouTubeIsOffOrNotConnected_ShouldRefuseThePreview()
    {
        var connected = await ArrangeAsync();
        await ItemVideoAsync(connected);
        var unconnected = await ArrangeAsync(channel: false);
        await ItemVideoAsync(unconnected);

        var notConnected = Error(await CallAsync(unconnected));
        _settings.Client = null;
        var off = Error(await CallAsync(connected));

        notConnected.Code.ShouldBe("conflict");
        notConnected.Message.ShouldContain("no connected YouTube channel");
        off.Code.ShouldBe("not_found");
        off.Message.ShouldContain("not set up");
    }

    [Test]
    public async Task Delete_WhenItIsASprintDemo_ShouldMarkTheSprint()
    {
        var arranged = await ArrangeAsync();
        var videoId = await OnYouTubeAsync();
        await using var database = await OpenDatabaseAsync();
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: videoId);

        var preview = await CallAsync(arranged);
        preview.ResultText().ShouldContain("This is the sprint's current demo.");
        await OkAsync(arranged, plan: preview.Structured().GetProperty("plan").GetString());

        _client.Inner.Deletes.ShouldContain(videoId);
        var row = await SprintRowAsync(sprintId);
        row.State.ShouldBe("deleted");
        row.DeletedBy.ShouldBe(SeedIds.Users.Joel);
        row.DeletedAt.ShouldNotBeNull();
    }

    [Test]
    public async Task DeleteVideo_WhenFeatureDemo_ShouldMarkItDeleted()
    {
        var arranged = await ArrangeAsync();
        var (oldId, currentId) = (await OnYouTubeAsync(), await OnYouTubeAsync());
        await using var database = await OpenDatabaseAsync();
        var feature = await FeatureDemoRows.ReadyAsync(database, await FeatureDemoRows.FinishedFeatureAsync(database, arranged.ProjectId));
        await database.ExecuteAsync(
            "UPDATE feature_demo SET youtube_state = 'published', youtube_video_id = @currentId, youtube_privacy = 'unlisted', youtube_attempted_at = now() WHERE feature_id = @FeatureId",
            new { currentId, feature.FeatureId });
        await FeatureDemoRows.ReplacedVideoAsync(database, feature, oldId);
        var itemKey = await database.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @ItemId", new { feature.ItemId });
        var item = arranged with { ItemId = feature.ItemId!.Value, Key = itemKey! };

        var older = await CallAsync(item, Naming(oldId));
        older.ResultText().ShouldContain("This is an older video of the demo, replaced when it was remade.");
        await OkAsync(item, Naming(oldId), older.Structured().GetProperty("plan").GetString());
        var current = await CallAsync(item, Naming(currentId));
        current.ResultText().ShouldContain("This is the Feature's current demo.");
        await OkAsync(item, Naming(currentId), current.Structured().GetProperty("plan").GetString());

        const string Marked = "SELECT youtube_state || ' ' || (youtube_deleted_at IS NOT NULL) || ' ' || youtube_deleted_by FROM ";
        var expected = $"deleted true {SeedIds.Users.Joel}";
        (await database.ExecuteScalarAsync<string>($"{Marked} feature_demo WHERE youtube_video_id = @currentId", new { currentId })).ShouldBe(expected);
        (await database.ExecuteScalarAsync<string>($"{Marked} feature_demo_replaced_video WHERE youtube_video_id = @oldId", new { oldId })).ShouldBe(expected);
        ((RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>()).Events
            .Where(e => e.Name == UsageEventNames.ItemVideoYouTubeDeleted && e.ProjectId == arranged.ProjectId)
            .Select(e => e.Properties[UsageProps.VideoKind])
            .ShouldBe(["featureDemo", "featureDemo"]);
    }

    [Test]
    public async Task Delete_WhenItIsAReplacedDemo_ShouldLeaveTheCurrentOneAlone()
    {
        var arranged = await ArrangeAsync();
        var (oldId, currentId) = (await OnYouTubeAsync(), await OnYouTubeAsync());
        await using var database = await OpenDatabaseAsync();
        var (sprintId, _, _) = await PublishedVideoRows.InsertSprintDemoAsync(database, arranged.ProjectId, arranged.ItemId, youTubeVideoId: currentId);
        var replacedRow = await PublishedVideoRows.InsertReplacedDemoAsync(database, sprintId, arranged.ItemId, oldId);

        var preview = await CallAsync(arranged, Naming(oldId));
        preview.ResultText().ShouldContain("This is an older video of the demo, replaced when it was remade.");
        await OkAsync(arranged, Naming(oldId), preview.Structured().GetProperty("plan").GetString());

        (await ReplacedRowAsync(replacedRow)).State.ShouldBe("deleted");
        (await SprintRowAsync(sprintId)).State.ShouldBe("published");
        _client.Inner.VisibilityOf(currentId).ShouldNotBeNull();
        _client.Inner.VisibilityOf(oldId).ShouldBeNull();
    }

    [Test]
    public async Task Delete_WhenAlreadyGoneFromYouTube_ShouldMarkItAndSaySo()
    {
        var arranged = await ArrangeAsync();
        var (rowId, videoId) = await ItemVideoAsync(arranged);
        var plan = await PlanAsync(arranged);
        _client.Inner.Forget(videoId);

        var reply = await CallAsync(arranged, plan: plan);

        reply.ResultText().ShouldContain("was already deleted. ShipLean has it marked as deleted.");
        reply.Structured().GetProperty("was_already_gone").GetBoolean().ShouldBeTrue();
        (await ItemRowAsync(rowId)).State.ShouldBe("deleted");
    }

    [TestCase(YouTubeFailureKind.Quota)]
    [TestCase(YouTubeFailureKind.Rejected)]
    [TestCase(YouTubeFailureKind.Revoked)]
    [TestCase(YouTubeFailureKind.Network)]
    public async Task Delete_WhenYouTubeFails_ShouldBeConflictAndKeepItPublished(YouTubeFailureKind kind)
    {
        var arranged = await ArrangeAsync();
        var (rowId, _) = await ItemVideoAsync(arranged);
        var plan = await PlanAsync(arranged);
        _client.DeleteThrows = new YouTubeFailureException(kind, $"YouTube said {kind}.");

        var error = Error(await CallAsync(arranged, plan: plan));

        error.Code.ShouldBe("conflict");
        error.Message.ShouldBe($"YouTube said {kind}.");
        var row = await ItemRowAsync(rowId);
        row.State.ShouldBe("published");
        row.DeletedAt.ShouldBeNull();
    }

    [Test]
    public async Task Delete_WhenTheIdBelongsToAnotherItem_ShouldBeNotFoundAndDeleteNothing()
    {
        var arranged = await ArrangeAsync();
        await ItemVideoAsync(arranged);
        await using var database = await OpenDatabaseAsync();
        var otherItem = await new WorkItemBuilder(arranged.ProjectId).WithType("story").InsertAsync(database);
        var (otherRow, otherId) = await ItemVideoAsync(arranged, itemId: otherItem);

        var error = Error(await CallAsync(arranged, Naming(otherId)));

        error.Code.ShouldBe("not_found");
        error.Field.ShouldBe("video");
        _client.Inner.Deletes.ShouldNotContain(otherId);
        (await ItemRowAsync(otherRow)).State.ShouldBe("published");
    }

    [Test]
    public async Task Delete_WhenAMemberIsNotAnAdmin_ShouldRefusePreviewAndApply()
    {
        var arranged = await ArrangeAsync();
        var (rowId, videoId) = await ItemVideoAsync(arranged);
        var adminsPlan = await PlanAsync(arranged);

        var preview = Error(await CallAsync(arranged, user: TestUser.Priya));
        var apply = Error(await CallAsync(arranged, user: TestUser.Priya, plan: adminsPlan));

        preview.Code.ShouldBe("forbidden");
        apply.Code.ShouldBe("forbidden");
        _client.Inner.Deletes.ShouldNotContain(videoId);
        (await ItemRowAsync(rowId)).State.ShouldBe("published");
    }

    [Test]
    public async Task Delete_WhenNotAMember_ShouldNotFindTheItem()
    {
        var arranged = await ArrangeAsync();
        var (_, videoId) = await ItemVideoAsync(arranged);

        var error = Error(await CallAsync(arranged, user: TestUser.Tom));

        error.Code.ShouldBe("not_found");
        _client.Inner.Deletes.ShouldNotContain(videoId);
    }

    [Test]
    public async Task Delete_WhenThePlanIsForAnotherVideo_ShouldRefuse()
    {
        var arranged = await ArrangeAsync();
        var (_, first) = await ItemVideoAsync(arranged, PublishedVideoRows.Attached.Archived);
        var (secondRow, second) = await ItemVideoAsync(arranged);
        var plan = await PlanAsync(arranged, Naming(first));

        var error = Error(await CallAsync(arranged, Naming(second), plan: plan));

        error.Code.ShouldBe("validation");
        error.Field.ShouldBe("plan");
        _client.Inner.Deletes.ShouldNotContain(second);
        (await ItemRowAsync(secondRow)).State.ShouldBe("published");
    }

    [Test]
    public async Task Delete_WhenThePlanIsForAnotherItem_ShouldRefuse()
    {
        var arranged = await ArrangeAsync();
        await ItemVideoAsync(arranged);
        await using var database = await OpenDatabaseAsync();
        var otherItem = await new WorkItemBuilder(arranged.ProjectId).WithType("story").InsertAsync(database);
        var otherKey = await database.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @otherItem", new { otherItem });
        var (otherRow, otherId) = await ItemVideoAsync(arranged, itemId: otherItem);
        var plan = await PlanAsync(arranged);

        var error = Error(await CallAsync(arranged with { ItemId = otherItem, Key = otherKey! }, plan: plan));

        error.Code.ShouldBe("validation");
        error.Field.ShouldBe("plan");
        _client.Inner.Deletes.ShouldNotContain(otherId);
        (await ItemRowAsync(otherRow)).State.ShouldBe("published");
    }

    [Test]
    public async Task Delete_WhenAUsedPlanMeetsANewVideo_ShouldRefuse()
    {
        var arranged = await ArrangeAsync();
        await ItemVideoAsync(arranged, PublishedVideoRows.Attached.Archived);
        var plan = await PlanAsync(arranged);
        await OkAsync(arranged, plan: plan);
        var (newRow, newId) = await ItemVideoAsync(arranged);

        var error = Error(await CallAsync(arranged, plan: plan));

        error.Code.ShouldBe("validation");
        error.Field.ShouldBe("plan");
        _client.Inner.Deletes.ShouldNotContain(newId);
        (await ItemRowAsync(newRow)).State.ShouldBe("published");
    }

    [Test]
    public async Task Delete_WhenANonMemberAppliesAPlan_ShouldNotFindTheItem()
    {
        var arranged = await ArrangeAsync();
        var (rowId, videoId) = await ItemVideoAsync(arranged);
        var adminsPlan = await PlanAsync(arranged);

        var error = Error(await CallAsync(arranged, user: TestUser.Tom, plan: adminsPlan));

        error.Code.ShouldBe("not_found");
        _client.Inner.Deletes.ShouldNotContain(videoId);
        (await ItemRowAsync(rowId)).State.ShouldBe("published");
    }

    [Test]
    public async Task Delete_WhenApplied_ShouldTrackOneEventWithItsKind()
    {
        var arranged = await ArrangeAsync();
        await ItemVideoAsync(arranged);
        var demo = await ArrangeAsync();
        var videoId = await OnYouTubeAsync();
        await using var database = await OpenDatabaseAsync();
        await PublishedVideoRows.InsertSprintDemoAsync(database, demo.ProjectId, demo.ItemId, youTubeVideoId: videoId);
        var itemPlan = await PlanAsync(arranged);
        var demoPlan = await PlanAsync(demo);
        Usage.Events.Where(e => e.Name == UsageEventNames.ItemVideoYouTubeDeleted).ShouldBeEmpty();

        await OkAsync(arranged, plan: itemPlan);
        _client.DeleteThrows = new YouTubeFailureException(YouTubeFailureKind.Network, "YouTube could not be reached.");
        Error(await CallAsync(demo, plan: demoPlan)).Code.ShouldBe("conflict");

        var events = Usage.Events.Where(e => e.Name == UsageEventNames.ItemVideoYouTubeDeleted).ToList();
        events.Select(e => (e.Outcome, e.ErrorCode, e.Surface, e.ProjectId, Kind: (string)e.Properties[UsageProps.VideoKind])).ShouldBe(
        [
            (UsageOutcome.Ok, null, UsageSurface.Mcp, arranged.ProjectId, "itemVideo"),
            (UsageOutcome.Error, "conflict", UsageSurface.Mcp, demo.ProjectId, "sprintDemo"),
        ]);
    }
}
