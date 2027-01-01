using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Features.Demos.Runs;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Demos;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.AgentDispatch;

namespace ShipLean.WebApi.Tests.Demos;

// What a delivered demo says about itself on the sprint's Demo tab and the Feature's Demo page alike, over the real routes: each test runs for both.
// The thumbnail's pointer and the YouTube columns are written by SQL.
[TestFixture]
public class DemoNoticesTests : ApiFixture
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // The demo's owner is the sprint, or the Feature for a Feature demo.
    private sealed record Arranged(bool OfFeature, Guid ProjectId, Guid OwnerId, Guid ItemId, string Path);

    // What both replies carry.
    private sealed record Reply(string Status, SprintDemoVideoDto? Video, SprintDemoYouTubeDto YouTube, IReadOnlyList<DemoNoticeDto> Notices);

    private async Task<Guid> AddFileAsync(Guid itemId, string name, string contentType, byte[] bytes)
    {
        using var scope = Host.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IAttachmentStore>().AddAsync(itemId, name, contentType, new MemoryStream(bytes))).Id;
    }

    // A demo delivered an hour ago and called ready, with the chapters file's features (left out of the file when null) and a thumbnail unless told otherwise.
    private async Task<Arranged> ReadyAsync(NpgsqlConnection database, bool ofFeature, Func<Guid, Task<string?>> features, bool thumbnail = true)
    {
        var projectId = (await AgentDispatchArrange.CreateAsync(database, Api.ActingAs(TestUser.Joel))).Project.Id;
        var demo = ofFeature ? await FeatureAsync(database, projectId) : await SprintAsync(database, projectId);
        var member = await features(projectId) is { } list ? $",\"features\":{list}" : string.Empty;
        var json = $$"""{"durationSeconds":60,"chapters":[{"title":"Intro","startSeconds":0}]{{member}}}""";
        var chapters = await AddFileAsync(demo.ItemId, "chapters.json", "application/json", Encoding.UTF8.GetBytes(json));
        Guid? image = thumbnail ? await AddFileAsync(demo.ItemId, "thumbnail.png", "image/png", Png) : null;
        await database.ExecuteAsync(
            ofFeature
                ? "UPDATE feature_demo SET chapters_attachment_id = @chapters, thumbnail_attachment_id = @image WHERE feature_id = @OwnerId"
                : "UPDATE sprint SET demo_chapters_attachment_id = @chapters, demo_thumbnail_attachment_id = @image WHERE id = @OwnerId",
            new { chapters, image, demo.OwnerId });
        return demo;
    }

    private static async Task<Arranged> FeatureAsync(NpgsqlConnection database, Guid projectId)
    {
        await database.ExecuteAsync("UPDATE project SET sprints_enabled = false WHERE id = @projectId", new { projectId });
        var feature = await FeatureDemoRows.ReadyAsync(
            database, await FeatureDemoRows.FinishedFeatureAsync(database, projectId), TimeProvider.System.GetUtcNow().AddHours(-1));
        return new Arranged(true, projectId, feature.FeatureId, feature.ItemId!.Value, $"api/projects/{projectId}/work-items/by-key/{feature.FeatureKey}/demo");
    }

    private async Task<Arranged> SprintAsync(NpgsqlConnection database, Guid projectId)
    {
        var sprintId = await DemoRunArrange.NewSprintAsync(database, projectId);
        using var scope = Host.Services.CreateScope();
        var itemId = await scope.ServiceProvider.GetRequiredService<IDemoRunStarter>().GetOrCreateItemAsync(projectId, sprintId, "Sprint 23", CancellationToken.None);
        var video = await AddFileAsync(itemId, "sprint-demo.mp4", "video/mp4", new byte[16]);
        await database.ExecuteAsync(
            """
            UPDATE sprint SET rollover_status = 'decided', demo_requested_at = now() - interval '2 hours', demo_requested_by = @by, demo_requested_via = 'button',
                              demo_delivered_at = now() - interval '1 hour', demo_video_attachment_id = @video, demo_duration_seconds = 60
            WHERE id = @sprintId
            """,
            new { by = SeedIds.Users.Joel, video, sprintId });
        return new Arranged(false, projectId, sprintId, itemId, $"api/sprints/{sprintId}/demo");
    }

    // A remake asked for after the delivery, whose link ran out.
    private static Task FailARemakeAsync(NpgsqlConnection database, Arranged demo)
        => database.ExecuteAsync(
            demo.OfFeature
                ? "UPDATE feature_demo SET requested_at = now() - interval '10 minutes', upload_expires_at = now() - interval '5 minutes' WHERE feature_id = @OwnerId"
                : "UPDATE sprint SET demo_requested_at = now() - interval '10 minutes', demo_upload_expires_at = now() - interval '5 minutes' WHERE id = @OwnerId",
            new { demo.OwnerId });

    private static Task WarnAsync(NpgsqlConnection database, Arranged demo, string state)
        => database.ExecuteAsync(
            demo.OfFeature
                ? """
                  UPDATE feature_demo SET youtube_state = @state, youtube_video_id = 'yt-1', youtube_privacy = 'unlisted', youtube_warning = 'No thumbnail set.',
                      youtube_deleted_at = now(), youtube_deleted_by = @by WHERE feature_id = @OwnerId
                  """
                : """
                  UPDATE sprint SET demo_youtube_state = @state, demo_youtube_video_id = 'yt-1', demo_youtube_privacy = 'unlisted', demo_youtube_warning = 'No thumbnail set.',
                      demo_youtube_deleted_at = now(), demo_youtube_deleted_by = @by WHERE id = @OwnerId
                  """,
            new { state, by = SeedIds.Users.Joel, demo.OwnerId });

    private async Task<Reply> ReadAsync(Arranged demo)
    {
        using var response = await Api.ActingAs(TestUser.Joel).GetAsync(demo.Path);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonSerializer.Deserialize<Reply>(text, Wire)!;
    }

    private static Task<string?> Nothing(Guid projectId) => Task.FromResult<string?>("[]");

    [TestCase(false)]
    [TestCase(true)]
    public async Task Get_WhenYouTubeWarnedAboutTheVideo_ShouldCarryTheWarning(bool ofFeature)
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ReadyAsync(database, ofFeature, Nothing);
        await WarnAsync(database, demo, "published");

        var reply = await ReadAsync(demo);

        (reply.Status, reply.YouTube.Warning).ShouldBe(("ready", "No thumbnail set."));
    }

    // Deleting a video from YouTube leaves its warning in the row.
    [TestCase(false, "deleted")]
    [TestCase(true, "deleted")]
    [TestCase(false, "pending")]
    [TestCase(true, "pending")]
    public async Task Get_WhenTheWarnedVideoIsNotUp_ShouldCarryNoWarning(bool ofFeature, string state)
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ReadyAsync(database, ofFeature, Nothing);
        await WarnAsync(database, demo, state);

        var reply = await ReadAsync(demo);

        (reply.Status, reply.YouTube.State.ToString().ToLowerInvariant(), reply.YouTube.Warning).ShouldBe(("ready", state, null));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Get_WhenARemakeFailedOverAWarnedVideo_ShouldCarryNoWarning(bool ofFeature)
    {
        await using var database = await OpenDatabaseAsync();
        var demo = await ReadyAsync(database, ofFeature, Nothing);
        await WarnAsync(database, demo, "published");
        await FailARemakeAsync(database, demo);

        var reply = await ReadAsync(demo);

        (reply.Status, reply.YouTube.State, reply.YouTube.Warning).ShouldBe(("failed", YouTubeDemoState.Published, null));
    }
}
