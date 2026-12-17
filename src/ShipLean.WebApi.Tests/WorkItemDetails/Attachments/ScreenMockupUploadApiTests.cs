using System.Net;
using System.Net.Http.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

// The screenMockup upload parameter (D30): a replacement keeps the mark unless it says otherwise, a new name starts unmarked, a refused true stores nothing, and the attach_file upload URL carries the mark.
[TestFixture]
public class ScreenMockupUploadApiTests : ApiFixture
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
    public async Task Upload_WhenScreenMockupTrue_ShouldStoreItMarked()
    {
        var url = await NewItemUrlAsync("feature");

        var uploaded = await AttachmentUploads.UploadAsync(Client, $"{url}?screenMockup=true", "home.png", "image/png", ScreenMockupFeatures.Picture);

        uploaded.ScreenMockup.ShouldBeTrue();
        (await ListAsync(url)).Single().ScreenMockup.ShouldBeTrue();
    }

    [Test]
    public async Task Upload_WhenNoParameterAndNewName_ShouldBeUnmarked()
    {
        var url = await NewItemUrlAsync("feature");

        var uploaded = await AttachmentUploads.UploadAsync(Client, url, "home.png", "image/png", ScreenMockupFeatures.Picture);

        uploaded.ScreenMockup.ShouldBeFalse();
    }

    [Test]
    public async Task Upload_WhenReplacingAMarkedFileWithoutTheParameter_ShouldKeepTheMark()
    {
        var url = await NewItemUrlAsync("feature");
        await AttachmentUploads.UploadAsync(Client, $"{url}?screenMockup=true", "home.png", "image/png", ScreenMockupFeatures.Picture);

        var replaced = await AttachmentUploads.UploadAsync(Client, url, "home.png", "image/png", [9, 9]);

        replaced.ReplacedCount.ShouldBe(1);
        replaced.ScreenMockup.ShouldBeTrue();
        (await ListAsync(url)).Single().ScreenMockup.ShouldBeTrue();
    }

    [Test]
    public async Task Upload_WhenReplacingWithScreenMockupFalse_ShouldClearIt()
    {
        var url = await NewItemUrlAsync("feature");
        await AttachmentUploads.UploadAsync(Client, $"{url}?screenMockup=true", "home.png", "image/png", ScreenMockupFeatures.Picture);

        var replaced = await AttachmentUploads.UploadAsync(Client, $"{url}?screenMockup=false", "home.png", "image/png", [9, 9]);

        replaced.ScreenMockup.ShouldBeFalse();
        (await ListAsync(url)).Single().ScreenMockup.ShouldBeFalse();
    }

    [Test]
    public async Task Upload_WhenReplacingAMarkedPictureWithAZip_ShouldDropTheMark()
    {
        var url = await NewItemUrlAsync("feature");
        await AttachmentUploads.UploadAsync(Client, $"{url}?screenMockup=true", "shot", "image/png", ScreenMockupFeatures.Picture);

        var replaced = await AttachmentUploads.UploadAsync(Client, url, "shot", "application/zip", [9, 9]);

        replaced.ScreenMockup.ShouldBeFalse();
    }

    [Test]
    public async Task Upload_WhenScreenMockupTrueOnAStory_ShouldStoreNothing()
    {
        var url = await NewItemUrlAsync("story");

        using var response = await AttachmentUploads.PostAsync(Client, $"{url}?screenMockup=true", "home.png", "image/png", ScreenMockupFeatures.Picture);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Error.ShouldBe("Only a Feature's files can be screen mock-ups.");
        (await ListAsync(url)).ShouldBeEmpty();
    }

    [Test]
    public async Task Upload_WhenScreenMockupTrueOnAZip_ShouldStoreNothing()
    {
        var url = await NewItemUrlAsync("feature");

        using var response = await AttachmentUploads.PostAsync(Client, $"{url}?screenMockup=true", "bundle.zip", "application/zip", [1, 2]);

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Error.ShouldBe("Only a picture or an HTML page can be a screen mock-up.");
        (await ListAsync(url)).ShouldBeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task UploadUrl_WhenGrantCarriesScreenMockup_ShouldApplyIt(bool screenMockup)
    {
        var item = await NewItemAsync("feature");
        var token = await IssueUploadTokenAsync(item, screenMockup);

        using var put = await Client.PutAsync($"api/uploads/{Uri.EscapeDataString(token)}", new ByteArrayContent(ScreenMockupFeatures.Picture));

        put.StatusCode.ShouldBe(HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
        (await ListAsync(ScreenMockupFeatures.UploadUrl(item))).Single().ScreenMockup.ShouldBe(screenMockup);
    }

    [Test]
    public async Task UploadUrl_WhenGrantCarriesNoMarkAndReplacesAMarkedFile_ShouldKeepTheMark()
    {
        var item = await NewItemAsync("feature");
        await AttachmentUploads.UploadAsync(Client, $"{ScreenMockupFeatures.UploadUrl(item)}?screenMockup=true", "home.png", "image/png", ScreenMockupFeatures.Picture);
        var token = await IssueUploadTokenAsync(item, null);

        using var put = await Client.PutAsync($"api/uploads/{Uri.EscapeDataString(token)}", new ByteArrayContent([7, 7]));

        put.StatusCode.ShouldBe(HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
        (await ListAsync(ScreenMockupFeatures.UploadUrl(item))).Single().ScreenMockup.ShouldBeTrue();
    }

    private async Task<string> IssueUploadTokenAsync(Guid item, bool? screenMockup)
    {
        using var scope = Host.Services.CreateScope();
        var issued = await scope.ServiceProvider.GetRequiredService<ITransferTokens>().IssueAsync(
            new NewTransfer(TransferKind.Upload, item, null, "home.png", "image/png", SeedIds.Users.Joel, null, "Test Agent (unverified)", ScreenMockup: screenMockup));
        return issued.Token;
    }

    private async Task<Guid> NewItemAsync(string type)
    {
        await using var connection = await OpenDatabaseAsync();
        return await ScreenMockupFeatures.InsertAsync(connection, type);
    }

    private async Task<string> NewItemUrlAsync(string type) => ScreenMockupFeatures.UploadUrl(await NewItemAsync(type));

    private Task<List<AttachmentDto>> ListAsync(string url) => AttachmentWire.GetAsync<List<AttachmentDto>>(Api, url);
}
