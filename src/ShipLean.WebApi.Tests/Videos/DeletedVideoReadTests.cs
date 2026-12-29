using System.Net;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Identity;
using ShipLean.Contracts;
using ShipLean.Core;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.Transport;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Videos;

// What an attachment of a video deleted from YouTube reads as, over /api and in get_work_item.
[TestFixture]
public class DeletedVideoReadTests : McpFixture
{
    private const string Name = "Saved cards.mp4";

    // A past moment, so the label never says "today". It is the next day in Bangkok.
    private static readonly DateTimeOffset DeletedAt = new(2025, 3, 10, 20, 0, 0, TimeSpan.Zero);

    private sealed record Arranged(Guid ItemId, string Key);

    [SetUp]
    public Task ResetZone() => SetViewerZoneAsync(null);

    // The app keeps a user's zone for a minute, so a change made in SQL is forgotten there too.
    private async Task SetViewerZoneAsync(string? zone)
    {
        await using var database = await OpenDatabaseAsync();
        await database.ExecuteAsync("UPDATE app_user SET time_zone = @zone WHERE id = @id", new { zone, id = SeedIds.Users.Joel });
        Host.Services.GetRequiredService<UserSessions>().Forget(SeedIds.Users.Joel);
    }

    // An item with one video that Priya deleted from YouTube. The row keeps what a published video had, so the read has something to leave out.
    private async Task<Arranged> ArrangeAsync()
    {
        await using var database = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin), (SeedIds.Users.Priya, ProjectRole.Member));
        var itemId = await new WorkItemBuilder(project.Id).WithType("story").InsertAsync(database);
        var (videoId, _) = await PublishedVideoRows.InsertItemVideoAsync(
            database, itemId, "deleted", "abc123XYZ_-", deletion: new PublishedVideoRows.Deletion(SeedIds.Users.Priya, "Test Agent", DeletedAt));
        await database.ExecuteAsync(
            "UPDATE item_video SET youtube_failure = 'An old failure.', youtube_warning = 'An old warning.' WHERE id = @videoId", new { videoId });
        var key = await database.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @itemId", new { itemId });
        return new Arranged(itemId, key!);
    }

    private async Task<JsonElement> ApiYouTubeAsync(Arranged arranged)
    {
        using var response = await Api.ActingAs(TestUser.Joel).GetAsync($"api/work-items/{arranged.ItemId}/attachments");
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement.EnumerateArray().Single(a => a.GetProperty("name").GetString() == Name).GetProperty("youTube").Clone();
    }

    private static string LabelIn(string zone)
        => $"{DisplayDate.DayAt(DeletedAt, TimeProvider.System.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(zone))} by Priya Shah";

    [Test]
    public async Task Attachments_WhenTheVideoWasDeleted_ShouldSayWhenAndByWhom()
    {
        var arranged = await ArrangeAsync();

        var youTube = await ApiYouTubeAsync(arranged);

        youTube.GetProperty("state").GetString().ShouldBe("deleted");
        youTube.GetProperty("deletedLabel").GetString().ShouldBe(LabelIn("UTC"));
        youTube.GetProperty("url").ValueKind.ShouldBe(JsonValueKind.Null);
        youTube.GetProperty("privacy").ValueKind.ShouldBe(JsonValueKind.Null);
        youTube.GetProperty("failure").ValueKind.ShouldBe(JsonValueKind.Null);
        youTube.GetProperty("warning").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Attachments_WhenTheViewerIsInAnotherZone_ShouldUseTheirDay()
    {
        var arranged = await ArrangeAsync();
        await SetViewerZoneAsync("Asia/Bangkok");

        var youTube = await ApiYouTubeAsync(arranged);

        LabelIn("Asia/Bangkok").ShouldNotBe(LabelIn("UTC"));
        youTube.GetProperty("deletedLabel").GetString().ShouldBe(LabelIn("Asia/Bangkok"));
    }

    [Test]
    public async Task GetWorkItem_WhenTheVideoWasDeleted_ShouldShowTheState()
    {
        var arranged = await ArrangeAsync();

        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadOnly), "get_work_item", $$"""{"key":"{{arranged.Key}}"}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var youTube = reply.Structured().GetProperty("attachments").EnumerateArray().Single(a => a.GetProperty("name").GetString() == Name).GetProperty("youtube");
        youTube.GetProperty("state").GetString().ShouldBe("deleted");
        youTube.GetProperty("deleted").GetString().ShouldBe(LabelIn("UTC"));
        // get_work_item leaves out what is null, so a deleted video has these two fields and no others.
        youTube.EnumerateObject().Select(p => p.Name).ShouldBe(["state", "deleted"], ignoreOrder: true);
    }
}
