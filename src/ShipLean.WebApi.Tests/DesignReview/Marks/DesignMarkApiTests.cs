using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

namespace ShipLean.WebApi.Tests.DesignReview.Marks;

// POST api/attachments/{id}/design and ?design= on upload (C8), on Features of their own in SHIP (design review is on in the seed).
[TestFixture]
public class DesignMarkApiTests : ApiFixture
{
    private static readonly string BlobRoot = Path.Combine(Path.GetTempPath(), $"shiplean-blobs-{Guid.NewGuid():N}");

    private static readonly byte[] Page = "<html><body><h1>Design</h1></body></html>"u8.ToArray();

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore>(new LocalDiskBlobStore(BlobRoot));

    [OneTimeTearDown]
    public void DeleteBlobs()
    {
        if (Directory.Exists(BlobRoot))
        {
            Directory.Delete(BlobRoot, recursive: true);
        }
    }

    [Test]
    public async Task Mark_WhenAnHtmlPageOnAFeature_ShouldMarkItAsADesign()
    {
        var url = await NewFeatureUrlAsync();
        var uploaded = await AttachmentUploads.UploadAsync(Client, url, "page.html", "text/html", Page);

        using var response = await Api.PostJsonAsync($"api/attachments/{uploaded.Id}/design", new DesignMarkRequest(true));

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var marked = (await response.Content.ReadFromJsonAsync<AttachmentDto>()).ShouldNotBeNull();
        (marked.Design, marked.ScreenMockup).ShouldBe((true, false));
        (await ListAsync(url)).Single().Design.ShouldBeTrue();
    }

    [Test]
    public async Task Mark_WhenNotHtml_ShouldRefuseNotADesign()
    {
        var url = await NewFeatureUrlAsync();
        var uploaded = await AttachmentUploads.UploadAsync(Client, url, "home.png", "image/png", ScreenMockupFeatures.Picture);

        using var response = await Api.PostJsonAsync($"api/attachments/{uploaded.Id}/design", new DesignMarkRequest(true));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.NotADesign);
        (await ListAsync(url)).Single().Design.ShouldBeFalse();
    }

    [Test]
    public async Task Upload_WhenDesignTrue_ShouldMarkTheNewVersion()
    {
        var url = await NewFeatureUrlAsync();

        var first = await AttachmentUploads.UploadAsync(Client, $"{url}?design=true", "page.html", "text/html", Page);
        var next = await AttachmentUploads.UploadAsync(Client, url, "page.html", "text/html", "<html><body>v2</body></html>"u8.ToArray());

        first.Design.ShouldBeTrue();
        next.Design.ShouldBeTrue();
        (await ListAsync(url)).Single().Design.ShouldBeTrue();
    }

    private async Task<string> NewFeatureUrlAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return ScreenMockupFeatures.UploadUrl(await ScreenMockupFeatures.InsertAsync(connection, "feature"));
    }

    private Task<List<AttachmentDto>> ListAsync(string url) => AttachmentWire.GetAsync<List<AttachmentDto>>(Api, url);
}
