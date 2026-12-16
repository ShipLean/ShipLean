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

// GET api/attachments/{id}/video: the video, its item and the item's other videos, and its refusals.
[TestFixture]
public class AttachmentVideoApiTests : ApiFixture
{
    private static readonly string ItemUrl = $"api/work-items/{SeedIds.WorkItems.Ship101}/attachments";

    private static readonly string BlobRoot = Path.Combine(Path.GetTempPath(), $"shiplean-blobs-{Guid.NewGuid():N}");

    protected override Action<IServiceCollection>? ConfigureTestServices => services
        => services.AddSingleton<IBlobStore>(new LocalDiskBlobStore(BlobRoot));

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [OneTimeTearDown]
    public void DeleteBlobs() => Directory.Delete(BlobRoot, recursive: true);

    private Task<AttachmentDto> UploadVideoAsync(string name, string contentType = "video/mp4")
        => AttachmentUploads.UploadAsync(Client, ItemUrl, name, contentType, [0, 0, 0, 24]);

    [Test]
    public async Task Video_WhenMemberOpensVideo_ShouldReturnAttachmentItemAndOtherVideos()
    {
        var first = await UploadVideoAsync("first.mp4");
        var second = await UploadVideoAsync("second.webm", "video/webm");
        var third = await UploadVideoAsync("third.mp4");
        await AttachmentUploads.UploadAsync(Client, ItemUrl, "notes.md", "text/markdown", "# notes"u8.ToArray());

        var view = await AttachmentWire.GetAsync<AttachmentVideoDto>(Api, $"api/attachments/{second.Id}/video");
        var others = view.OtherVideos.Select(v => v.Id).ToList();

        view.Attachment.Id.ShouldBe(second.Id);
        view.Attachment.Kind.ShouldBe(AttachmentKind.Video);
        view.WorkItem.Id.ShouldBe(SeedIds.WorkItems.Ship101);
        view.WorkItem.Key.ShouldNotBeNullOrWhiteSpace();
        others.ShouldNotContain(second.Id);
        others.Where(id => id == first.Id || id == third.Id).ShouldBe([first.Id, third.Id]);
        view.OtherVideos.ShouldAllBe(v => v.Kind == AttachmentKind.Video);
    }

    [Test]
    public async Task Video_WhenOpened_ShouldTrackOneViewWithKindVideo()
    {
        var added = await UploadVideoAsync("tracked.mp4");
        Recorder.Clear();

        using var response = await Api.GetAsync($"api/attachments/{added.Id}/video");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var tracked = Recorder.Events.Where(e => e.Name == UsageEventNames.AttachmentViewed).ShouldHaveSingleItem();
        tracked.Properties[UsageProps.AttachmentKind].ShouldBe("video");
    }

    [Test]
    public async Task Video_WhenAttachmentIsMarkdown_ShouldBeNotVideo()
    {
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, "plain.md", "text/markdown", "# hi"u8.ToArray());

        using var response = await Api.GetAsync($"api/attachments/{added.Id}/video");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.NotVideo);
    }

    [Test]
    public async Task Video_WhenNotMember_ShouldBeNotFound()
    {
        var added = await UploadVideoAsync("private.mp4");

        using var response = await Api.ActingAs(TestUser.Kai).GetAsync($"api/attachments/{added.Id}/video");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Video_WhenArchived_ShouldBeNotFound()
    {
        var added = await UploadVideoAsync("gone.mp4");
        (await Api.PostJsonAsync($"api/attachments/{added.Id}/archive")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var response = await Api.GetAsync($"api/attachments/{added.Id}/video");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
