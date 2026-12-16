using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

// POST api/attachments/{id}/plays: one play counted for a video, and the refusals shared with the video read.
[TestFixture]
public class AttachmentPlaysApiTests : ApiFixture
{
    private static readonly string ItemUrl = $"api/work-items/{SeedIds.WorkItems.Ship101}/attachments";

    private static readonly string BlobRoot = Path.Combine(Path.GetTempPath(), $"shiplean-blobs-{Guid.NewGuid():N}");

    protected override Action<IServiceCollection>? ConfigureTestServices => services
        => services.AddSingleton<IBlobStore>(new LocalDiskBlobStore(BlobRoot));

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [OneTimeTearDown]
    public void DeleteBlobs() => Directory.Delete(BlobRoot, recursive: true);

    [Test]
    public async Task Plays_WhenVideo_ShouldReturnNoContent()
    {
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, "play.mp4", "video/mp4", [0, 0, 0, 24]);
        Recorder.Clear();

        using var response = await Api.PostJsonAsync($"api/attachments/{added.Id}/plays");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Recorder.Events.Where(e => e.Name == UsageEventNames.AttachmentVideoPlayed).ShouldHaveSingleItem();
    }

    [Test]
    public async Task Plays_WhenNotVideo_ShouldBeNotVideo()
    {
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, "plain.txt", "text/plain", [65]);

        using var response = await Api.PostJsonAsync($"api/attachments/{added.Id}/plays");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.NotVideo);
    }

    [Test]
    public async Task Plays_WhenNotMember_ShouldBeNotFound()
    {
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, "private.mp4", "video/mp4", [0, 0, 0, 24]);

        using var response = await Api.ActingAs(TestUser.Kai).PostJsonAsync($"api/attachments/{added.Id}/plays");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
