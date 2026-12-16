using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Storage;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

// The type a file is stored under when it arrives without a usable one (a video name decides it), and how a MOV is served.
[TestFixture]
public class AttachmentVideoTypeApiTests : ApiFixture
{
    private static readonly string ItemUrl = $"api/work-items/{SeedIds.WorkItems.Ship101}/attachments";

    private static readonly string BlobRoot = Path.Combine(Path.GetTempPath(), $"shiplean-blobs-{Guid.NewGuid():N}");

    private static readonly byte[] Bytes = Enumerable.Range(0, 400).Select(i => (byte)(i % 251)).ToArray();

    protected override Action<IServiceCollection>? ConfigureTestServices => services
        => services.AddSingleton<IBlobStore>(new LocalDiskBlobStore(BlobRoot));

    [OneTimeTearDown]
    public void DeleteBlobs() => Directory.Delete(BlobRoot, recursive: true);

    [TestCase("clip.mp4", "application/octet-stream", "video/mp4")]
    [TestCase("clip.M4V", "application/octet-stream", "video/mp4")]
    [TestCase("clip.webm", "application/octet-stream", "video/webm")]
    [TestCase("clip.mov", "application/octet-stream", "video/quicktime")]
    [TestCase("clip.mp4", "binary/octet-stream", "video/mp4")]
    public async Task Upload_WhenVideoArrivesAsOctetStream_ShouldStoreVideoTypeAndKindVideo(string name, string declared, string expected)
    {
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, $"{Guid.NewGuid():N}-{name}", declared, Bytes);

        added.ContentType.ShouldBe(expected);
        added.Kind.ShouldBe(AttachmentKind.Video);
    }

    [Test]
    public async Task Upload_WhenMp4HasNoTypeAtAll_ShouldStoreVideoMp4AndKindVideo()
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Bytes), "file", $"{Guid.NewGuid():N}.mp4");
        using var upload = new HttpRequestMessage(HttpMethod.Post, ItemUrl) { Content = form };
        upload.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        using var response = await Client.SendAsync(upload);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var added = (await response.Content.ReadFromJsonAsync<AttachmentDto>())!;

        added.ContentType.ShouldBe("video/mp4");
        added.Kind.ShouldBe(AttachmentKind.Video);
    }

    [Test]
    public async Task Upload_WhenTypeIsDeclared_ShouldKeepIt()
    {
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, $"{Guid.NewGuid():N}.mp4", "text/plain", Bytes);

        added.ContentType.ShouldBe("text/plain");
        added.Kind.ShouldBe(AttachmentKind.File);
    }

    [Test]
    public async Task Upload_WhenOctetStreamAndOtherName_ShouldStayOctetStream()
    {
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, $"{Guid.NewGuid():N}.bin", "application/octet-stream", Bytes);

        added.ContentType.ShouldBe("application/octet-stream");
        added.Kind.ShouldBe(AttachmentKind.File);
    }

    [Test]
    public async Task Download_WhenQuicktime_ShouldServeVideoMp4WithRanges()
    {
        var name = $"{Guid.NewGuid():N}.mov";
        var added = await AttachmentUploads.UploadAsync(Client, ItemUrl, name, "video/quicktime", Bytes);
        using var request = new HttpRequestMessage(HttpMethod.Get, added.DownloadUrl);
        request.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        request.Headers.Range = RangeHeaderValue.Parse("bytes=0-99");

        using var response = await Client.SendAsync(request);

        added.ContentType.ShouldBe("video/quicktime");
        response.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(Bytes[..100]);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("video/mp4");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        response.Content.Headers.ContentDisposition.FileName.ShouldBe(name);
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("Content-Security-Policy").ShouldBe(["sandbox; frame-ancestors 'none'"]);
        response.Headers.ETag!.Tag.ShouldBe($"\"{added.Id:N}\"");
    }
}
