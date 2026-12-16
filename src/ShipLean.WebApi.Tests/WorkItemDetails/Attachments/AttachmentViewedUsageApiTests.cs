using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Storage;
using ShipLean.Contracts;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

// attachment.viewed from the content download and the Markdown read: a stream's ranged requests count nothing, a plain download
// counts once, and every view carries its attachment kind.
[TestFixture]
public class AttachmentViewedUsageApiTests : ApiFixture
{
    private static readonly string ItemUrl = $"api/work-items/{SeedIds.WorkItems.Ship101}/attachments";

    private static readonly string BlobRoot = Path.Combine(Path.GetTempPath(), $"shiplean-blobs-{Guid.NewGuid():N}");

    private static readonly byte[] Bytes = Enumerable.Range(0, 1000).Select(i => (byte)(i % 251)).ToArray();

    protected override Action<IServiceCollection>? ConfigureTestServices => services
        => services.AddSingleton<IBlobStore>(new LocalDiskBlobStore(BlobRoot));

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [OneTimeTearDown]
    public void DeleteBlobs() => Directory.Delete(BlobRoot, recursive: true);

    [TestCase("bytes=0-")]
    [TestCase("bytes=500-")]
    public async Task Download_WhenRanged_ShouldNotTrackView(string range)
    {
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, $"{Guid.NewGuid():N}.mp4", "video/mp4", Bytes);
        Recorder.Clear();
        using var request = new HttpRequestMessage(HttpMethod.Get, added.DownloadUrl);
        request.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        request.Headers.Range = RangeHeaderValue.Parse(range);

        using var response = await Client.SendAsync(request);
        await response.Content.ReadAsByteArrayAsync();

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.PartialContent);
        Recorder.Events.Where(e => e.Name == UsageEventNames.AttachmentViewed).ShouldBeEmpty();
    }

    [TestCase("clip.mp4", "video/mp4", "video")]
    [TestCase("doc.pdf", "application/pdf", "file")]
    public async Task Download_WhenNotRanged_ShouldTrackOneViewWithKind(string name, string type, string kind)
    {
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, $"{Guid.NewGuid():N}-{name}", type, Bytes);
        Recorder.Clear();

        using var response = await Client.GetAsync(added.DownloadUrl);
        await response.Content.ReadAsByteArrayAsync();

        var view = Recorder.Events.Where(e => e.Name == UsageEventNames.AttachmentViewed).ShouldHaveSingleItem();
        view.Outcome.ShouldBe(UsageOutcome.Ok);
        view.Surface.ShouldBe(UsageSurface.Web);
        view.Properties[UsageProps.AttachmentKind].ShouldBe(kind);
        view.ProjectId.ShouldNotBeNull();
    }

    [Test]
    public async Task View_WhenMarkdown_ShouldTrackKindMarkdown()
    {
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, $"{Guid.NewGuid():N}.md", "text/markdown", "# notes"u8.ToArray());
        Recorder.Clear();

        using var response = await Api.GetAsync($"api/attachments/{added.Id}/markdown");

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        var view = Recorder.Events.Where(e => e.Name == UsageEventNames.AttachmentViewed).ShouldHaveSingleItem();
        view.Properties[UsageProps.AttachmentKind].ShouldBe("markdown");
    }
}
