using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Attachments;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

// IScreenMockupMarks, the MCP side of marking: one result per name, and a name that fails does not stop the rest.
[TestFixture]
public class ScreenMockupMarksTests : ApiFixture
{
    private static readonly string BlobRoot = Path.Combine(Path.GetTempPath(), $"shiplean-blobs-{Guid.NewGuid():N}");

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
    public async Task SetAsync_WhenOneNameIsMissing_ShouldReportItAndMarkTheRest()
    {
        var item = await NewFeatureAsync();
        var url = ScreenMockupFeatures.UploadUrl(item);
        await AttachmentUploads.UploadAsync(Client, url, "a.png", "image/png", ScreenMockupFeatures.Picture);
        await AttachmentUploads.UploadAsync(Client, url, "b.html", "text/html", "<p>b</p>"u8.ToArray());

        var results = await SetAsync(item, ["a.png", "missing.png", "b.html"], true);

        results.ShouldBe(
            [
                new ScreenMockupMarkResult("a.png", true, null),
                new ScreenMockupMarkResult("missing.png", null, "not_found"),
                new ScreenMockupMarkResult("b.html", true, null),
            ]);
        (await AttachmentWire.GetAsync<List<AttachmentDto>>(Api, url)).Select(a => a.ScreenMockup).ShouldBe([true, true]);
    }

    [Test]
    public async Task SetAsync_WhenAFileCannotBeMarked_ShouldReportTheMessageAndMarkTheRest()
    {
        var item = await NewFeatureAsync();
        var url = ScreenMockupFeatures.UploadUrl(item);
        await AttachmentUploads.UploadAsync(Client, url, "bundle.zip", "application/zip", [1, 2]);
        await AttachmentUploads.UploadAsync(Client, url, "a.png", "image/png", ScreenMockupFeatures.Picture);

        var results = await SetAsync(item, ["bundle.zip", "a.png"], true);

        results.ShouldBe(
            [
                new ScreenMockupMarkResult("bundle.zip", null, "Only a picture or an HTML page can be a screen mock-up."),
                new ScreenMockupMarkResult("a.png", true, null),
            ]);
    }

    [Test]
    public async Task SetAsync_WhenUnmarking_ShouldReportFalse()
    {
        var item = await NewFeatureAsync();
        await AttachmentUploads.UploadAsync(Client, $"{ScreenMockupFeatures.UploadUrl(item)}?screenMockup=true", "a.png", "image/png", ScreenMockupFeatures.Picture);

        var results = await SetAsync(item, ["a.png"], false);

        results.ShouldBe([new ScreenMockupMarkResult("a.png", false, null)]);
    }

    private async Task<IReadOnlyList<ScreenMockupMarkResult>> SetAsync(Guid item, string[] names, bool screenMockup)
    {
        using var scope = Host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IScreenMockupMarks>().SetAsync(item, names, screenMockup);
    }

    private async Task<Guid> NewFeatureAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        return await ScreenMockupFeatures.InsertAsync(connection, "feature");
    }
}
