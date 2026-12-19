using ShipLean.Application.Fakes.Blobs;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Usage;
using ShipLean.LocalEnvironment.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Design;

// attach_file's screen_mockup, mark_attachment, design_mockups and get_work_item's mark, as Joel in SHIP (Design on in the seed). Each test makes its own Feature.
[TestFixture]
public class DesignMockupToolsTests : McpFixture
{
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    protected override bool WithProbeTools => false;

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices?.Invoke(services);
        services.AddSingleton<IBlobStore, InMemoryBlobStore>();
    };

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());

    private const string Html = "PGh0bWw+PGJvZHk+eDwvYm9keT48L2h0bWw+";

    [Test]
    public async Task AttachFile_WhenDesignTrue_ShouldMarkIt()
    {
        var key = await FeatureAsync();

        var result = await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"d.html","content_type":"text/html","base64":"{{Html}}","design":true}""");

        result.GetProperty("design").GetBoolean().ShouldBeTrue();
        (await DesignMarkAsync(result.GetProperty("attachment_id").GetGuid())).ShouldBeTrue();
    }

    [Test]
    public async Task AttachFile_WhenUploadedThroughTheLink_ShouldKeepTheDesignMark()
    {
        var key = await FeatureAsync();
        var reply = await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"u.html","content_type":"text/html","design":true}""");
        var path = new Uri(reply.GetProperty("upload_url").GetString()!).AbsolutePath;

        using var response = await Client.PutAsync(path, new ByteArrayContent(Convert.FromBase64String(Html)));

        response.EnsureSuccessStatusCode();
        await using var connection = await OpenDatabaseAsync();
        var marked = await connection.QuerySingleAsync<bool>(
            "SELECT a.design FROM attachment a JOIN work_item w ON w.id = a.work_item_id WHERE a.name = 'u.html' AND a.archived_at IS NULL AND w.key = @key", new { key });
        marked.ShouldBeTrue();
    }

    [Test]
    public async Task MarkAttachment_WhenDesign_ShouldMarkWithoutTouchingTheFile()
    {
        var key = await FeatureAsync();
        var added = await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"m.html","content_type":"text/html","base64":"{{Html}}"}""");
        var id = added.GetProperty("attachment_id").GetGuid();

        var result = await ToolAsync("mark_attachment", $$"""{"item":"{{key}}","names":["m.html"],"design":true}""");

        var line = result.GetProperty("results").EnumerateArray().Single();
        (line.GetProperty("status").GetString(), line.GetProperty("design").GetBoolean(), line.GetProperty("screen_mockup").GetBoolean()).ShouldBe(("marked", true, false));
        (await DesignMarkAsync(id)).ShouldBeTrue();
        await using var connection = await OpenDatabaseAsync();
        (await connection.QuerySingleAsync<int>("SELECT count(*) FROM attachment WHERE work_item_id = (SELECT work_item_id FROM attachment WHERE id = @id) AND name = 'm.html'", new { id })).ShouldBe(1);
    }

    [Test]
    public async Task MarkAttachment_WhenNeitherMarkGiven_ShouldBeValidation()
    {
        var key = await FeatureAsync();

        await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"m.html","content_type":"text/html","base64":"{{Html}}"}""");

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "mark_attachment", $$"""{"item":"{{key}}","names":["m.html"]}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        var error = reply.Structured().GetProperty("error");
        (error.GetProperty("code").GetString(), error.GetProperty("field").GetString()).ShouldBe(("validation", "screen_mockup"));
    }

    [Test]
    public async Task MarkAttachment_WhenBothMarksOnAPicture_ShouldRefuseAndLeaveItUnmarked()
    {
        var key = await FeatureAsync();
        var added = await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"home.png","content_type":"image/png","base64":"{{Png}}"}""");

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "mark_attachment", $$"""{"item":"{{key}}","names":["home.png"],"screen_mockup":true,"design":true}""");

        reply.IsToolError().ShouldBeTrue(reply.Body);
        var id = added.GetProperty("attachment_id").GetGuid();
        (await MarkAsync(id), await DesignMarkAsync(id)).ShouldBe((false, false));
    }

    [Test]
    public async Task MarkAttachment_WhenMixedMarks_ShouldWordTheSummaryFromTheLines()
    {
        var key = await FeatureAsync();
        await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"w.html","content_type":"text/html","base64":"{{Html}}","screen_mockup":true}""");
        var token = await TokenAsync(TestUser.Joel, ReadWrite);

        var designOnly = await CallToolAsync(token, "mark_attachment", $$"""{"item":"{{key}}","names":["w.html"],"screen_mockup":false,"design":true}""");
        var unmarkDesign = await CallToolAsync(token, "mark_attachment", $$"""{"item":"{{key}}","names":["w.html"],"screen_mockup":true,"design":false}""");
        var bothOff = await CallToolAsync(token, "mark_attachment", $$"""{"item":"{{key}}","names":["w.html"],"screen_mockup":false,"design":false}""");

        designOnly.ResultText().ShouldContain("1 of 1 files marked on");
        unmarkDesign.ResultText().ShouldContain("1 of 1 files marked on");
        bothOff.ResultText().ShouldContain("1 of 1 files unmarked on");
    }

    [Test]
    public async Task MarkAttachment_WhenOnlyDesignGiven_ShouldTrackDesignMarkedNotMockupMarked()
    {
        var key = await FeatureAsync();
        await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"t.html","content_type":"text/html","base64":"{{Html}}"}""");
        var events = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();
        var designBefore = events.Events.Count(e => e.Name == UsageEventNames.AttachmentDesignMarked);
        var mockupBefore = events.Events.Count(e => e.Name == UsageEventNames.AttachmentMockupMarked);

        await ToolAsync("mark_attachment", $$"""{"item":"{{key}}","names":["t.html"],"design":true}""");
        await ToolAsync("mark_attachment", $$"""{"item":"{{key}}","names":["t.html"],"screen_mockup":true}""");

        events.Events.Count(e => e.Name == UsageEventNames.AttachmentDesignMarked).ShouldBe(designBefore + 1);
        events.Events.Count(e => e.Name == UsageEventNames.AttachmentMockupMarked).ShouldBe(mockupBefore + 1);
    }

    [Test]
    public async Task DesignMockups_WhenReviewOff_ShouldLeaveDesignAndOpenCommentsOutOfThePages()
    {
        await SetReviewAsync(false);
        try
        {
            var result = await ToolAsync("design_mockups", """{"item":"SHIP-104"}""");

            var pages = result.GetProperty("feature").GetProperty("pages").EnumerateArray().ToList();
            pages.ShouldNotBeEmpty();
            pages.Count(page => page.EnumerateObject().Any(p => p.Name is "design" or "open_comments")).ShouldBe(0);
            pages.Select(page => page.GetProperty("name").GetString()).ShouldBe(["dashboard.html"]);
        }
        finally
        {
            await SetReviewAsync(true);
        }
    }

    [Test]
    public async Task MarkAttachment_WhenDesignOnlyAndEveryNameFails_ShouldStillTrackDesignMarked()
    {
        var key = await FeatureAsync();
        var events = (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();
        var designBefore = events.Events.Count(e => e.Name == UsageEventNames.AttachmentDesignMarked);

        await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "mark_attachment", $$"""{"item":"{{key}}","names":["missing.html"],"design":true}""");

        events.Events.Count(e => e.Name == UsageEventNames.AttachmentDesignMarked).ShouldBe(designBefore + 1);
    }

    [Test]
    public async Task DesignMockups_WhenReviewOffAndListingFeatures_ShouldLeaveDesignsOutOfTheLines()
    {
        await SetReviewAsync(false);
        try
        {
            var result = await ToolAsync("design_mockups", """{"project":"SHIP"}""");

            var lines = result.GetProperty("features").EnumerateArray().ToList();
            lines.ShouldNotBeEmpty();
            lines.Count(line => line.TryGetProperty("designs", out _)).ShouldBe(0);
        }
        finally
        {
            await SetReviewAsync(true);
        }
    }

    private async Task SetReviewAsync(bool on)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_review_enabled = @on WHERE id = @id", new { on, id = SeedIds.Projects.Ship });
    }

    [Test]
    public async Task AttachFile_WhenScreenMockupTrue_ShouldMarkIt()
    {
        var key = await FeatureAsync();

        var result = await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"a.png","content_type":"image/png","base64":"{{Png}}","screen_mockup":true}""");

        result.GetProperty("screen_mockup").GetBoolean().ShouldBeTrue();
        (await MarkAsync(result.GetProperty("attachment_id").GetGuid())).ShouldBeTrue();
    }

    [Test]
    public async Task AttachFile_WhenReplacingWithoutScreenMockup_ShouldKeepTheMark()
    {
        var key = await FeatureAsync();
        await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"a.png","content_type":"image/png","base64":"{{Png}}","screen_mockup":true}""");

        var result = await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"a.png","content_type":"image/png","base64":"{{Png}}"}""");

        result.GetProperty("replaced").GetBoolean().ShouldBeTrue();
        result.GetProperty("screen_mockup").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task AttachFile_WhenUploadUrlWithScreenMockup_ShouldMarkAfterUpload()
    {
        var key = await FeatureAsync();
        var reply = await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"u.png","content_type":"image/png","screen_mockup":true}""");
        var path = new Uri(reply.GetProperty("upload_url").GetString()!).AbsolutePath;

        using var response = await Client.PutAsync(path, new ByteArrayContent(Convert.FromBase64String(Png)));

        response.EnsureSuccessStatusCode();
        await using var connection = await OpenDatabaseAsync();
        var marked = await connection.QuerySingleAsync<bool>(
            "SELECT a.screen_mockup FROM attachment a JOIN work_item w ON w.id = a.work_item_id WHERE a.name = 'u.png' AND a.archived_at IS NULL AND w.key = @key", new { key });
        marked.ShouldBeTrue();
    }

    [Test]
    public async Task MarkAttachment_WhenTwoNamesAndOneMissing_ShouldMarkOneAndReportTheOther()
    {
        var key = await FeatureAsync();
        var added = await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"b.png","content_type":"image/png","base64":"{{Png}}"}""");

        var result = await ToolAsync("mark_attachment", $$"""{"item":"{{key}}","names":["b.png","missing.png"],"screen_mockup":true}""");

        var lines = result.GetProperty("results").EnumerateArray().ToDictionary(line => line.GetProperty("name").GetString()!);
        lines["b.png"].GetProperty("status").GetString().ShouldBe("marked");
        lines["missing.png"].GetProperty("status").GetString().ShouldBe("not_found");
        (await MarkAsync(added.GetProperty("attachment_id").GetGuid())).ShouldBeTrue();
    }

    [Test]
    public async Task MarkAttachment_WhenNotAFeature_ShouldReportTheValidation()
    {
        var story = await ItemAsync("story");
        await ToolAsync("attach_file", $$"""{"feature":"{{story}}","name":"s.png","content_type":"image/png","base64":"{{Png}}"}""");

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "mark_attachment", $$"""{"item":"{{story}}","names":["s.png"],"screen_mockup":true}""");

        reply.IsToolError().ShouldBeTrue();
        reply.ResultText().ShouldContain("Only a Feature's files can be screen mock-ups.");
    }

    [Test]
    public async Task DesignMockups_WhenNoItem_ShouldListShip104()
    {
        var result = await ToolAsync("design_mockups", """{"project":"SHIP"}""");

        var ship104 = result.GetProperty("features").EnumerateArray().Single(f => f.GetProperty("key").GetString() == "SHIP-104");
        ship104.GetProperty("label").GetString().ShouldBe("Proposed");
        ship104.GetProperty("pages").GetInt32().ShouldBe(2);
        ship104.GetProperty("designs").GetInt32().ShouldBe(1);
        ship104.GetProperty("screens").GetInt32().ShouldBe(1);
        result.GetProperty("open_url").GetString()!.ShouldEndWith("/p/SHIP/design/mockups");
    }

    [Test]
    public async Task DesignMockups_WhenItem_ShouldGiveDownloadUrlsThatWork()
    {
        var result = await ToolAsync("design_mockups", """{"item":"SHIP-104"}""");

        var feature = result.GetProperty("feature");
        var pages = feature.GetProperty("pages").EnumerateArray().ToList();
        pages.Select(p => p.GetProperty("name").GetString()).ShouldBe(["dashboard.html", "review.html"]);
        var page = pages[0];
        (pages[1].GetProperty("design").GetBoolean(), pages[1].GetProperty("open_comments").GetInt32()).ShouldBe((true, 1));
        page.GetProperty("expires_at").GetDateTimeOffset().ShouldBeGreaterThan(Host.Services.GetRequiredService<TimeProvider>().GetUtcNow());
        var screen = feature.GetProperty("screens").EnumerateArray().Single();
        screen.GetProperty("dark").ValueKind.ShouldBe(JsonValueKind.Object);
        result.GetProperty("open_url").GetString()!.ShouldEndWith("/p/SHIP/design/mockups/SHIP-104");
        foreach (var url in new[] { page, pages[1], screen.GetProperty("light"), screen.GetProperty("dark") }.Select(file => file.GetProperty("download_url").GetString()!))
        {
            using var response = await Client.GetAsync(new Uri(url).AbsolutePath);
            response.EnsureSuccessStatusCode();
            (await response.Content.ReadAsByteArrayAsync()).ShouldNotBeEmpty();
        }
    }

    [Test]
    public async Task DesignMockups_WhenUnmarked_ShouldListAnUnmarkedPicture()
    {
        var key = await FeatureAsync();
        await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"plain.png","content_type":"image/png","base64":"{{Png}}","screen_mockup":false}""");

        var result = await ToolAsync("design_mockups", $$"""{"project":"SHIP","unmarked":true,"item":"{{key}}"}""");

        var group = result.GetProperty("unmarked").EnumerateArray().Single();
        group.GetProperty("key").GetString().ShouldBe(key);
        group.GetProperty("names").EnumerateArray().Select(name => name.GetString()).ShouldBe(["plain.png"]);
    }

    [Test]
    public async Task GetWorkItem_ShouldShowScreenMockupOnEachAttachment()
    {
        var key = await FeatureAsync();
        await ToolAsync("attach_file", $$"""{"feature":"{{key}}","name":"on.png","content_type":"image/png","base64":"{{Png}}","screen_mockup":true}""");
        await ToolAsync("attach_markdown", $$"""{"feature":"{{key}}","name":"off.md","content":"Text"}""");

        var result = await ToolAsync("get_work_item", $$"""{"key":"{{key}}"}""");

        var marks = result.GetProperty("attachments").EnumerateArray().ToDictionary(a => a.GetProperty("name").GetString()!, a => a.GetProperty("screen_mockup").GetBoolean());
        marks.ShouldBe(new Dictionary<string, bool> { ["on.png"] = true, ["off.md"] = false }, ignoreOrder: true);
    }

    private async Task<JsonElement> ToolAsync(string tool, string arguments)
    {
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), tool, arguments);
        reply.IsToolError().ShouldBeFalse($"{tool} {arguments}: {reply.Body}");
        return reply.Structured();
    }

    private Task<string> FeatureAsync() => ItemAsync("feature");

    private async Task<string> ItemAsync(string type)
    {
        await using var connection = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(SeedIds.Projects.Ship).WithType(type).WithTitle($"Design tools {type}").InsertAsync(connection);
        return await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id });
    }

    private async Task<bool> MarkAsync(Guid attachmentId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<bool>("SELECT screen_mockup FROM attachment WHERE id = @attachmentId", new { attachmentId });
    }

    private async Task<bool> DesignMarkAsync(Guid attachmentId)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<bool>("SELECT design FROM attachment WHERE id = @attachmentId", new { attachmentId });
    }
}
