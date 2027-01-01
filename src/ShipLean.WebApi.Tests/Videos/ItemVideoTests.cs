using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Application.Fakes.YouTube;
using ShipLean.Application.Features.Demos.Videos;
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

// publish_video end to end: the tool over /mcp, the upload link over HTTP, the publisher called directly and Retry, over the real database and attachment
// store with the fake YouTube client. It shows what ShipLean does when YouTube answers as the fake is told to, not that Google answers so.
[TestFixture]
public class ItemVideoTests : McpFixture
{
    private const string Tool = "publish_video";
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private FaultingYouTubeClient _client = new();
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
    public async Task Reset()
    {
        _client = new FaultingYouTubeClient();
        _settings.Client = new YouTubeClientSettings("client-id", "client-secret");
        Usage.Clear();
        // Videos left pending by another test must not be sent by this one's publisher.
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE item_video SET youtube_state = 'none' WHERE youtube_state = 'pending'");
    }

    private sealed record Arranged(ArrangedProject Project, Guid ItemId, string Key);

    private sealed record Row(string Title, string Description, string? Visibility, Guid? AttachmentId, string State, string? VideoId, string? Privacy, string? Failure);

    // A project with Joel as admin and Priya as member, an item of the type, and a channel at the visibility (none for no channel).
    private async Task<Arranged> ArrangeAsync(string type = "story", string? channelVisibility = "unlisted", string channelStatus = "connected")
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
        var itemId = await new WorkItemBuilder(project.Id).WithType(type).WithTitle("Research: saved cards").InsertAsync(database);
        var key = await database.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @itemId", new { itemId });
        if (channelVisibility is not null)
        {
            var issued = await _client.Inner.ExchangeCodeAsync(_settings.Client!, "code", "https://x.test/cb", CancellationToken.None);
            var stored = Host.Services.GetRequiredService<IntegrationTokens>().Protect(issued.RefreshToken);
            await database.ExecuteAsync(
                """
                INSERT INTO project_youtube_channel (id, project_id, status, channel_id, channel_title, visibility, refresh_token, connected_by)
                VALUES (@id, @projectId, @channelStatus, 'UC-fake-channel', 'Fake channel', @channelVisibility, @stored, @user)
                """,
                new { id = Guid.NewGuid(), projectId = project.Id, channelStatus, channelVisibility, stored, user = SeedIds.Users.Joel });
        }

        return new Arranged(project, itemId, key!);
    }

    private async Task<McpReply> CallAsync(Arranged arranged, string arguments, TestUser? user = null, string? plan = null)
    {
        var json = JsonNode.Parse(arguments)!.AsObject();
        json["key"] = arranged.Key;
        if (plan is not null)
        {
            json["plan"] = plan;
        }

        return await CallToolAsync(await TokenAsync(user ?? TestUser.Priya, ReadWritePlan), Tool, json.ToJsonString());
    }

    private async Task<JsonElement> OkAsync(Arranged arranged, string arguments, TestUser? user = null, string? plan = null)
    {
        var reply = await CallAsync(arranged, arguments, user, plan);
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured();
    }

    private static (string Code, string? Field, string Message) Error(McpReply reply)
    {
        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        return (error.GetProperty("code").GetString()!, error.TryGetProperty("field", out var field) ? field.GetString() : null, error.GetProperty("message").GetString()!);
    }

    // Preview then apply, as an agent does; returns the applied result.
    private async Task<JsonElement> PublishAsync(Arranged arranged, string arguments)
    {
        var preview = await OkAsync(arranged, arguments);
        preview.GetProperty("applied").GetBoolean().ShouldBeFalse();
        return await OkAsync(arranged, arguments, plan: preview.GetProperty("plan").GetString());
    }

    private Task<HttpResponseMessage> UploadAsync(JsonElement applied, byte[] video)
        => Client.PutAsync(new Uri(applied.GetProperty("upload_url").GetString()!).PathAndQuery.TrimStart('/'), new ByteArrayContent(video));

    private async Task<JsonElement> UploadedAsync(JsonElement applied, byte[]? video = null)
    {
        using var response = await UploadAsync(applied, video ?? DemoUploadArrange.Mp4());
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private async Task<IReadOnlyList<Row>> RowsAsync(Guid itemId)
    {
        await using var database = await OpenDatabaseAsync();
        return [.. await database.QueryAsync<Row>(
            """
            SELECT title, description, visibility, attachment_id AS AttachmentId, youtube_state AS State, youtube_video_id AS VideoId, youtube_privacy AS Privacy,
                   youtube_failure AS Failure
            FROM item_video WHERE work_item_id = @itemId ORDER BY created_at
            """,
            new { itemId })];
    }

    // get_work_item's attachment of that name.
    private async Task<JsonElement> AttachmentAsync(Arranged arranged, string name)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Priya, ReadOnly), "get_work_item", $$"""{"key":"{{arranged.Key}}"}""");
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return reply.Structured().GetProperty("attachments").EnumerateArray().Single(a => a.GetProperty("name").GetString() == name);
    }

    private ItemVideoYouTubePublisher Publisher() => ActivatorUtilities.CreateInstance<ItemVideoYouTubePublisher>(Host.Services);

    // A PNG as the sniff sees one: the signature, then an IHDR chunk header.
    private static byte[] Png() => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 5, 0, 0, 0, 2, 0xD0, 8, 2, 0, 0, 0];

    private Task<HttpResponseMessage> UploadThumbnailAsync(JsonElement applied, byte[] image)
        => Client.PutAsync(new Uri(applied.GetProperty("thumbnail_upload_url").GetString()!).PathAndQuery.TrimStart('/'), new ByteArrayContent(image));

    private async Task<string?> WarningAsync(Guid itemId)
    {
        await using var database = await OpenDatabaseAsync();
        return await database.ExecuteScalarAsync<string?>("SELECT youtube_warning FROM item_video WHERE work_item_id = @itemId", new { itemId });
    }

    [Test]
    public async Task Forward_WhenTagsCategoryAndLanguageAreGiven_ShouldSendThemWithTheVideo()
    {
        var arranged = await ArrangeAsync();
        var arguments = """{"title":"Saved cards","tags":[" saved cards ","checkout","Checkout",""],"category":"science_and_technology","language":"th"}""";
        var preview = await OkAsync(arranged, arguments);
        (await CallAsync(arranged, arguments)).ResultText().ShouldContain("with 2 tags, in category science_and_technology, in language th");
        await UploadedAsync(await OkAsync(arranged, arguments, plan: preview.GetProperty("plan").GetString()));

        (await Publisher().PublishDueAsync()).ShouldBe(1);

        var upload = _client.Inner.Uploads.ShouldHaveSingleItem().Upload;
        upload.Tags.ShouldBe(["saved cards", "checkout"]);
        upload.CategoryId.ShouldBe("28");
        upload.Language.ShouldBe("th");
    }

    [Test]
    public async Task Publish_WhenTheTagsChangeAfterThePreview_ShouldRefuseThePlan()
    {
        var arranged = await ArrangeAsync();
        var preview = await OkAsync(arranged, """{"title":"Saved cards","tags":["checkout"]}""");

        var error = Error(await CallAsync(arranged, """{"title":"Saved cards","tags":["refunds"]}""", plan: preview.GetProperty("plan").GetString()));

        error.Field.ShouldBe("plan");
        (await RowsAsync(arranged.ItemId)).ShouldBeEmpty();
    }

    [Test]
    public async Task Publish_WhenAThumbnailIsAsked_ShouldHandBackASecondOneUseLink()
    {
        var arranged = await ArrangeAsync();

        var applied = await PublishAsync(arranged, """{"title":"Saved cards","thumbnail":true}""");

        applied.GetProperty("thumbnail_upload_url").GetString().ShouldNotBeNull().ShouldContain("/api/uploads/video/thumbnail?token=");
        applied.GetProperty("thumbnail_command").GetString().ShouldNotBeNull().ShouldStartWith("curl --fail-with-body -T thumbnail.png '");
        applied.GetProperty("max_thumbnail_bytes").GetInt64().ShouldBe(2L * 1024 * 1024);
    }

    [Test]
    public async Task Publish_WhenNoThumbnailIsAsked_ShouldHandBackNoThumbnailLink()
    {
        var arranged = await ArrangeAsync();

        var applied = await PublishAsync(arranged, """{"title":"Saved cards"}""");

        applied.GetProperty("thumbnail_upload_url").ValueKind.ShouldBe(JsonValueKind.Null);
        applied.GetProperty("thumbnail_command").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Forward_WhenTheThumbnailHasNotLanded_ShouldWaitThenSendBoth()
    {
        var arranged = await ArrangeAsync();
        var applied = await PublishAsync(arranged, """{"title":"Saved cards","thumbnail":true}""");
        await UploadedAsync(applied);

        (await Publisher().PublishDueAsync()).ShouldBe(0);
        _client.Inner.Uploads.ShouldBeEmpty();

        using (var thumbnail = await UploadThumbnailAsync(applied, Png()))
        {
            thumbnail.StatusCode.ShouldBe(HttpStatusCode.OK, await thumbnail.Content.ReadAsStringAsync());
        }

        (await AttachmentAsync(arranged, "Saved cards thumbnail.png")).GetProperty("via").GetString().ShouldBe("publish_video");
        (await Publisher().PublishDueAsync()).ShouldBe(1);
        var sent = _client.Inner.Uploads.ShouldHaveSingleItem();
        var set = _client.Inner.ThumbnailOf(sent.VideoId).ShouldNotBeNull();
        set.ContentType.ShouldBe("image/png");
        set.Content.ToArray().ShouldBe(Png());
        (await WarningAsync(arranged.ItemId)).ShouldBeNull();
        var counted = await Usage.WaitForAsync(e => e.Name == UsageEventNames.ItemVideoYouTubeSent && e.ProjectId == arranged.Project.Id, Wait);
        counted.Properties[UsageProps.Thumbnail].ShouldBe(true);
        counted.Properties[UsageProps.Playlist].ShouldBe(false);
    }

    [Test]
    public async Task Forward_WhenTheThumbnailLinkExpiredUnused_ShouldSendTheVideoWithAWarning()
    {
        var arranged = await ArrangeAsync();
        await UploadedAsync(await PublishAsync(arranged, """{"title":"Saved cards","thumbnail":true}"""));
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE item_video SET thumbnail_expires_at = '2000-01-01T00:00:00Z' WHERE work_item_id = @itemId", new { itemId = arranged.ItemId });
        }

        (await Publisher().PublishDueAsync()).ShouldBe(1);

        _client.Inner.ThumbnailOf(_client.Inner.Uploads.ShouldHaveSingleItem().VideoId).ShouldBeNull();
        (await WarningAsync(arranged.ItemId)).ShouldBe("No thumbnail arrived before its link expired, so YouTube picked a frame.");
    }

    [Test]
    public async Task Forward_WhenYouTubeRefusesTheThumbnail_ShouldPublishTheVideoAndSayWhy()
    {
        var arranged = await ArrangeAsync();
        var applied = await PublishAsync(arranged, """{"title":"Saved cards","thumbnail":true}""");
        await UploadedAsync(applied);
        using (var thumbnail = await UploadThumbnailAsync(applied, Png()))
        {
            thumbnail.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        _client.Inner.RefuseThumbnails = true;

        (await Publisher().PublishDueAsync()).ShouldBe(1);

        (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem().State.ShouldBe("published");
        var youTube = (await AttachmentAsync(arranged, "Saved cards.mp4")).GetProperty("youtube");
        youTube.GetProperty("state").GetString().ShouldBe("published");
        youTube.GetProperty("warning").GetString().ShouldNotBeNull().ShouldStartWith("YouTube didn't take the thumbnail");
        var counted = await Usage.WaitForAsync(e => e.Name == UsageEventNames.ItemVideoYouTubeSent && e.ProjectId == arranged.Project.Id, Wait);
        counted.Outcome.ShouldBe(UsageOutcome.Ok);
        counted.Properties[UsageProps.Thumbnail].ShouldBe(false);
    }

    // Given back instead, the video would be sent again by the next host, and the channel would have it twice.
    [Test]
    public async Task Forward_WhenTheHostStopsDuringTheThumbnail_ShouldStillRecordTheVideo()
    {
        var arranged = await ArrangeAsync();
        var applied = await PublishAsync(arranged, """{"title":"Saved cards","thumbnail":true}""");
        await UploadedAsync(applied);
        using (var thumbnail = await UploadThumbnailAsync(applied, Png()))
        {
            thumbnail.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var stopping = new CancellationTokenSource();
        _client.BeforeThumbnail = stopping.Cancel;

        await Should.ThrowAsync<OperationCanceledException>(() => Publisher().PublishDueAsync(stopping.Token));

        var sent = _client.Inner.Uploads.ShouldHaveSingleItem();
        var row = (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem();
        (row.State, row.VideoId).ShouldBe(("published", sent.VideoId));
        _client.Inner.ThumbnailOf(sent.VideoId).ShouldNotBeNull();
    }

    [Test]
    public async Task Forward_WhenTheHostStopsWhileTheVideoIsChecked_ShouldStillRecordTheVideo()
    {
        var arranged = await ArrangeAsync();
        await UploadedAsync(await PublishAsync(arranged, """{"title":"Saved cards"}"""));
        using var stopping = new CancellationTokenSource();
        _client.BeforeReadBack = stopping.Cancel;

        await Should.ThrowAsync<OperationCanceledException>(() => Publisher().PublishDueAsync(stopping.Token));

        var sent = _client.Inner.Uploads.ShouldHaveSingleItem();
        var row = (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem();
        (row.State, row.VideoId).ShouldBe(("published", sent.VideoId));
    }

    // The link is given back on a refused thumbnail, so the agent can send the right file on the same link.
    [Test]
    public async Task UploadThumbnail_WhenNotAPngOrJpeg_ShouldRefuseItAndKeepTheLinkLive()
    {
        var arranged = await ArrangeAsync();
        var applied = await PublishAsync(arranged, """{"title":"Saved cards","thumbnail":true}""");

        using (var refused = await UploadThumbnailAsync(applied, "GIF89a not this"u8.ToArray()))
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using var accepted = await UploadThumbnailAsync(applied, Png());
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task UploadThumbnail_WhenTheVideoLinkIsUsedForIt_ShouldRefuse()
    {
        var arranged = await ArrangeAsync();
        var applied = await PublishAsync(arranged, """{"title":"Saved cards","thumbnail":true}""");
        var videoToken = new Uri(applied.GetProperty("upload_url").GetString()!).Query;

        using var refused = await Client.PutAsync($"api/uploads/video/thumbnail{videoToken}", new ByteArrayContent(Png()));

        refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Forward_WhenAPlaylistIsGiven_ShouldAddTheVideoToIt()
    {
        var arranged = await ArrangeAsync();
        await UploadedAsync(await PublishAsync(arranged, $$"""{"title":"Saved cards","playlist_id":"{{FakeYouTubeClient.Playlist}}"}"""));

        (await Publisher().PublishDueAsync()).ShouldBe(1);

        _client.Inner.PlaylistItems.ShouldBe([(FakeYouTubeClient.Playlist, _client.Inner.Uploads.ShouldHaveSingleItem().VideoId)]);
        (await WarningAsync(arranged.ItemId)).ShouldBeNull();
        (await Usage.WaitForAsync(e => e.Name == UsageEventNames.ItemVideoYouTubeSent && e.ProjectId == arranged.Project.Id, Wait))
            .Properties[UsageProps.Playlist].ShouldBe(true);
    }

    [Test]
    public async Task Forward_WhenThePlaylistIsNotTheChannels_ShouldPublishTheVideoAndSayWhy()
    {
        var arranged = await ArrangeAsync();
        await UploadedAsync(await PublishAsync(arranged, """{"title":"Saved cards","playlist_id":"PLsomeone-elses"}"""));

        (await Publisher().PublishDueAsync()).ShouldBe(1);

        (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem().State.ShouldBe("published");
        (await WarningAsync(arranged.ItemId)).ShouldNotBeNull().ShouldStartWith("The video wasn't added to playlist PLsomeone-elses:");
    }

    [Test]
    public async Task Publish_WhenPreviewed_ShouldSayWhatItWouldPublishAndWriteNothing()
    {
        var arranged = await ArrangeAsync();

        var reply = await CallAsync(arranged, """{"title":"Saved cards: what we found","description":"0:00 Intro\n1:10 Findings"}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var preview = reply.Structured();
        preview.GetProperty("applied").GetBoolean().ShouldBeFalse();
        preview.GetProperty("channel").GetString().ShouldBe("Fake channel");
        preview.GetProperty("visibility").GetString().ShouldBe("unlisted");
        preview.GetProperty("file_name").GetString().ShouldBe("Saved cards- what we found.mp4");
        preview.GetProperty("upload_url").ValueKind.ShouldBe(JsonValueKind.Null);
        reply.ResultText().ShouldContain("100 uploads a day");
        (await RowsAsync(arranged.ItemId)).ShouldBeEmpty();
    }

    [TestCase("story")]
    [TestCase("feature")]
    public async Task Publish_WhenApplied_ShouldWriteTheVideoAndHandBackAOneUseUploadLink(string type)
    {
        var arranged = await ArrangeAsync(type);

        var applied = await PublishAsync(arranged, """{"title":"Saved cards","description":"What we found.","visibility":"public"}""");

        applied.GetProperty("applied").GetBoolean().ShouldBeTrue();
        applied.GetProperty("upload_url").GetString().ShouldNotBeNull().ShouldContain("/api/uploads/video?token=");
        applied.GetProperty("command").GetString().ShouldNotBeNull().ShouldStartWith("curl --fail-with-body -T video.mp4 '");
        applied.GetProperty("max_video_bytes").GetInt64().ShouldBeGreaterThan(25L * 1024 * 1024);
        applied.GetProperty("visibility").GetString().ShouldBe("public");
        var row = (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem();
        row.ShouldBe(new Row("Saved cards", "What we found.", "public", null, "none", null, null, null));
    }

    [Test]
    public async Task Publish_WhenArgumentsDifferFromThePreview_ShouldRefuseAndWriteNothing()
    {
        var arranged = await ArrangeAsync();
        var preview = await OkAsync(arranged, """{"title":"Saved cards"}""");

        var error = Error(await CallAsync(arranged, """{"title":"Something else"}""", plan: preview.GetProperty("plan").GetString()));

        error.Field.ShouldBe("plan");
        (await RowsAsync(arranged.ItemId)).ShouldBeEmpty();
    }

    [Test]
    public async Task Publish_WhenTheChannelIsNotConnected_ShouldPointToTheSettingsPage()
    {
        var arranged = await ArrangeAsync(channelStatus: "pending");

        var error = Error(await CallAsync(arranged, """{"title":"Saved cards"}"""));

        error.Code.ShouldBe(ApiErrorCodes.Conflict);
        error.Message.ShouldContain("Connect YouTube");
    }

    [Test]
    public async Task Publish_WhenYouTubeOffOnTheInstance_ShouldBeNotFound()
    {
        var arranged = await ArrangeAsync();
        _settings.Client = null;

        Error(await CallAsync(arranged, """{"title":"Saved cards"}""")).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [TestCase("""{"title":""}""", "title")]
    [TestCase("""{"title":"A <b>bold</b> title"}""", "title")]
    [TestCase("""{"title":"Fine","description":"See <here>"}""", "description")]
    [TestCase("""{"title":"Fine","visibility":"everyone"}""", "visibility")]
    [TestCase("""{"title":"Fine","tags":["a <b>"]}""", "tags")]
    [TestCase("""{"title":"Fine","tags":["one, two"]}""", "tags")]
    [TestCase("""{"title":"Fine","category":"cooking"}""", "category")]
    [TestCase("""{"title":"Fine","language":"english!"}""", "language")]
    [TestCase("""{"title":"Fine","playlist_id":"has space"}""", "playlist_id")]
    public async Task Publish_WhenTheTextOrVisibilityIsRefused_ShouldNameTheField(string arguments, string field)
    {
        var arranged = await ArrangeAsync();

        Error(await CallAsync(arranged, arguments)).Field.ShouldBe(field);
    }

    [Test]
    public async Task Publish_WhenNotAMember_ShouldNotFindTheItem()
    {
        var arranged = await ArrangeAsync();

        Error(await CallAsync(arranged, """{"title":"Saved cards"}""", TestUser.Tom)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Upload_WhenAnMp4Arrives_ShouldAttachItToTheItemAndQueueItForYouTube()
    {
        var arranged = await ArrangeAsync();
        var applied = await PublishAsync(arranged, """{"title":"Saved cards"}""");

        var uploaded = await UploadedAsync(applied);

        uploaded.GetProperty("key").GetString().ShouldBe(arranged.Key);
        uploaded.GetProperty("name").GetString().ShouldBe("Saved cards.mp4");
        uploaded.GetProperty("toYouTube").GetBoolean().ShouldBeTrue();
        var row = (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem();
        row.AttachmentId.ShouldBe(uploaded.GetProperty("attachmentId").GetGuid());
        row.State.ShouldBe("pending");
        var attachment = await AttachmentAsync(arranged, "Saved cards.mp4");
        attachment.GetProperty("via").GetString().ShouldBe("publish_video");
        attachment.GetProperty("youtube").GetProperty("state").GetString().ShouldBe("pending");
    }

    [Test]
    public async Task Upload_WhenTheLinkIsUsedTwice_ShouldRefuseTheSecond()
    {
        var arranged = await ArrangeAsync();
        var applied = await PublishAsync(arranged, """{"title":"Saved cards"}""");
        await UploadedAsync(applied);

        using var again = await UploadAsync(applied, DemoUploadArrange.Mp4());

        again.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // The link is given back on a refused upload, so the agent can send the right file on the same link.
    [Test]
    public async Task Upload_WhenNotAnMp4_ShouldRefuseItAndKeepTheLinkLive()
    {
        var arranged = await ArrangeAsync();
        var applied = await PublishAsync(arranged, """{"title":"Saved cards"}""");

        using var refused = await UploadAsync(applied, "not a video at all"u8.ToArray());

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem().AttachmentId.ShouldBeNull();
        await UploadedAsync(applied);
    }

    [Test]
    public async Task Upload_WhenTheChannelWasDisconnectedMeanwhile_ShouldAttachButNotQueue()
    {
        var arranged = await ArrangeAsync();
        var applied = await PublishAsync(arranged, """{"title":"Saved cards"}""");
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE project_youtube_channel SET archived_at = now() WHERE project_id = @id", new { id = arranged.Project.Id });
        }

        var uploaded = await UploadedAsync(applied);

        uploaded.GetProperty("toYouTube").GetBoolean().ShouldBeFalse();
        (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem().State.ShouldBe("none");
        (await AttachmentAsync(arranged, "Saved cards.mp4")).TryGetProperty("youtube", out _).ShouldBeFalse();
    }

    [Test]
    public async Task Forward_WhenPending_ShouldSendTheTitleDescriptionAndVisibilityAndRecordTheVideo()
    {
        var arranged = await ArrangeAsync(channelVisibility: "unlisted");
        var video = DemoUploadArrange.Mp4();
        await UploadedAsync(await PublishAsync(arranged, """{"title":"Saved cards","description":"0:00 Intro\n1:10 Findings","visibility":"public"}"""), video);

        (await Publisher().PublishDueAsync()).ShouldBe(1);

        var sent = _client.Inner.Uploads.ShouldHaveSingleItem();
        sent.Upload.ShouldBe(new YouTubeUpload("Saved cards", "0:00 Intro\n1:10 Findings", YouTubeVisibility.Public, "video/mp4"));
        sent.Content.ToArray().ShouldBe(video);
        var row = (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem();
        row.State.ShouldBe("published");
        row.VideoId.ShouldBe(sent.VideoId);
        row.Privacy.ShouldBe("public");
        var youTube = (await AttachmentAsync(arranged, "Saved cards.mp4")).GetProperty("youtube");
        youTube.GetProperty("state").GetString().ShouldBe("published");
        youTube.GetProperty("url").GetString().ShouldBe($"https://www.youtube.com/watch?v={sent.VideoId}");
        youTube.GetProperty("privacy").GetString().ShouldBe("public");
        var counted = await Usage.WaitForAsync(e => e.Name == UsageEventNames.ItemVideoYouTubeSent && e.ProjectId == arranged.Project.Id, Wait);
        counted.Outcome.ShouldBe(UsageOutcome.Ok);
        counted.Surface.ShouldBe(UsageSurface.System);
    }

    [Test]
    public async Task Forward_WhenNoVisibilityWasAsked_ShouldUseTheChannels()
    {
        var arranged = await ArrangeAsync(channelVisibility: "private");
        await UploadedAsync(await PublishAsync(arranged, """{"title":"Saved cards"}"""));

        await Publisher().PublishDueAsync();

        _client.Inner.Uploads.ShouldHaveSingleItem().Upload.Visibility.ShouldBe(YouTubeVisibility.Private);
    }

    [Test]
    public async Task Forward_WhenYouTubeFails_ShouldRecordWhyAndRetryShouldSendItAgain()
    {
        var arranged = await ArrangeAsync();
        var uploaded = await UploadedAsync(await PublishAsync(arranged, """{"title":"Saved cards"}"""));
        var attachmentId = uploaded.GetProperty("attachmentId").GetGuid();
        _client.Inner.FailWith(YouTubeFailureKind.Quota);

        (await Publisher().PublishDueAsync()).ShouldBe(0);

        var failed = (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem();
        failed.State.ShouldBe("failed");
        failed.Failure.ShouldNotBeNullOrEmpty();
        (await AttachmentAsync(arranged, "Saved cards.mp4")).GetProperty("youtube").GetProperty("failure").GetString().ShouldBe(failed.Failure);
        (await Usage.WaitForAsync(e => e.Name == UsageEventNames.ItemVideoYouTubeSent && e.ProjectId == arranged.Project.Id, Wait)).Outcome.ShouldBe(UsageOutcome.Error);

        _client.Inner.FailWith(null);
        using var retried = await Api.ActingAs(TestUser.Priya).PostJsonAsync($"api/attachments/{attachmentId}/youtube/retry");
        retried.StatusCode.ShouldBe(HttpStatusCode.NoContent, await retried.Content.ReadAsStringAsync());
        (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem().State.ShouldBe("pending");
        (await Usage.WaitForAsync(e => e.Name == UsageEventNames.ItemVideoYouTubeRetried && e.ProjectId == arranged.Project.Id, Wait)).Outcome.ShouldBe(UsageOutcome.Ok);

        (await Publisher().PublishDueAsync()).ShouldBe(1);
        (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem().State.ShouldBe("published");
    }

    [Test]
    public async Task Forward_WhenTheVideoWasReplacedSinceTheUpload_ShouldFailAndSendNothing()
    {
        var arranged = await ArrangeAsync();
        var uploaded = await UploadedAsync(await PublishAsync(arranged, """{"title":"Saved cards"}"""));
        await using (var database = await OpenDatabaseAsync())
        {
            await database.ExecuteAsync("UPDATE attachment SET archived_at = now() WHERE id = @id", new { id = uploaded.GetProperty("attachmentId").GetGuid() });
        }

        await Publisher().PublishDueAsync();

        _client.Inner.Uploads.ShouldBeEmpty();
        (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem().Failure.ShouldBe(
            "The video is no longer on the work item, so there is nothing to send to YouTube. Publish it again.");
    }

    [Test]
    public async Task Retry_WhenTheSendHasNotFailed_ShouldBeConflict()
    {
        var arranged = await ArrangeAsync();
        var uploaded = await UploadedAsync(await PublishAsync(arranged, """{"title":"Saved cards"}"""));

        using var response = await Api.ActingAs(TestUser.Priya).PostJsonAsync($"api/attachments/{uploaded.GetProperty("attachmentId").GetGuid()}/youtube/retry");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Retry_WhenNotAMember_ShouldBeNotFound()
    {
        var arranged = await ArrangeAsync();
        var uploaded = await UploadedAsync(await PublishAsync(arranged, """{"title":"Saved cards"}"""));
        _client.Inner.FailWith(YouTubeFailureKind.Quota);
        await Publisher().PublishDueAsync();

        using var response = await Api.ActingAs(TestUser.Tom).PostJsonAsync($"api/attachments/{uploaded.GetProperty("attachmentId").GetGuid()}/youtube/retry");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RowsAsync(arranged.ItemId)).ShouldHaveSingleItem().State.ShouldBe("failed");
    }
}
