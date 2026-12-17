using System.Net;
using System.Net.Http.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

// POST /api/attachments/{id}/screen-mockup: marking needs a Feature and a picture or HTML page, unmarking always works, and it does not depend on the Design switch (D28).
// Joel is a project admin, Mei a plain member, Kai is in no project.
[TestFixture]
public class ScreenMockupApiTests : ApiFixture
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
    public async Task ScreenMockup_WhenMemberMarksAPictureOnAFeature_ShouldReturnItMarked()
    {
        var uploaded = await UploadAsync("feature", "home.png", "image/png");

        using var response = await Api.ActingAs(TestUser.Mei).PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(true));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var marked = (await response.Content.ReadFromJsonAsync<AttachmentDto>()).ShouldNotBeNull();
        marked.ScreenMockup.ShouldBeTrue();
        marked.Id.ShouldBe(uploaded.Id);
        (await ListAsync(uploaded.WorkItemId)).Single(a => a.Id == uploaded.Id).ScreenMockup.ShouldBeTrue();
    }

    [Test]
    public async Task ScreenMockup_WhenMarkingAnHtmlPage_ShouldMarkIt()
    {
        var uploaded = await UploadAsync("feature", "page.html", "text/html");

        using var response = await Api.PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(true));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<AttachmentDto>()).ShouldNotBeNull().ScreenMockup.ShouldBeTrue();
    }

    [Test]
    public async Task ScreenMockup_WhenMarkingAPictureOnAStory_ShouldBeValidation()
    {
        var uploaded = await UploadAsync("story", "home.png", "image/png");

        using var response = await Api.PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(true));

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Error.ShouldBe("Only a Feature's files can be screen mock-ups.");
        (await ListAsync(uploaded.WorkItemId)).Single(a => a.Id == uploaded.Id).ScreenMockup.ShouldBeFalse();
    }

    [Test]
    public async Task ScreenMockup_WhenMarkingAZip_ShouldBeValidation()
    {
        var uploaded = await UploadAsync("feature", "bundle.zip", "application/zip");

        using var response = await Api.PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(true));

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Error.ShouldBe("Only a picture or an HTML page can be a screen mock-up.");
    }

    [Test]
    public async Task ScreenMockup_WhenUnmarking_ShouldAlwaysWork()
    {
        var uploaded = await UploadAsync("feature", "home.png", "image/png");
        await Api.PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(true));
        await using (var connection = await OpenDatabaseAsync())
        {
            // The file stops being markable (it is a zip now), and clearing the mark still works.
            await connection.ExecuteAsync("UPDATE attachment SET content_type = 'application/zip', name = 'home.zip' WHERE id = @id", new { id = uploaded.Id });
        }

        using var response = await Api.PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(false));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<AttachmentDto>()).ShouldNotBeNull().ScreenMockup.ShouldBeFalse();
    }

    [Test]
    public async Task ScreenMockup_WhenSettingTheValueItAlreadyHas_ShouldChangeNothingAndPublishNothing()
    {
        var uploaded = await UploadAsync("feature", "home.png", "image/png");
        await Api.PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(true));
        using var watch = Watch();

        using var again = await Api.PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(true));
        var marker = await UploadAsync("feature", "marker.txt", "text/plain");

        again.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await again.Content.ReadFromJsonAsync<AttachmentDto>()).ShouldNotBeNull().ScreenMockup.ShouldBeTrue();
        // The marker upload's own event is the first one after the repeat: the repeat published none.
        (await watch.NextAsync<AttachmentsChanged>(e => true)).WorkItemId.ShouldBe(marker.WorkItemId);
    }

    [Test]
    public async Task ScreenMockup_WhenNotAMember_ShouldBeNotFound()
    {
        var uploaded = await UploadAsync("feature", "home.png", "image/png");

        using var response = await Api.ActingAs(TestUser.Kai).PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(true));

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound);
        error.Code.ShouldBe(ApiErrorCodes.NotFound);
        (await ListAsync(uploaded.WorkItemId)).Single(a => a.Id == uploaded.Id).ScreenMockup.ShouldBeFalse();
    }

    [Test]
    public async Task ScreenMockup_WhenAttachmentIsArchivedOrUnknown_ShouldBeNotFound()
    {
        var uploaded = await UploadAsync("feature", "home.png", "image/png");
        using var archive = await Api.PostJsonAsync($"api/attachments/{uploaded.Id}/archive");
        archive.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var archived = await Api.PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(true));
        using var unknown = await Api.PostJsonAsync($"api/attachments/{Guid.NewGuid()}/screen-mockup", new ScreenMockupRequest(true));

        foreach (var response in new[] { archived, unknown })
        {
            (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        }
    }

    [Test]
    public async Task ScreenMockup_WhenDesignIsOff_ShouldStillMark()
    {
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync("UPDATE project SET design_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Ship });
        }

        var uploaded = await UploadAsync("feature", "home.png", "image/png");

        using var response = await Api.PostJsonAsync(MarkUrl(uploaded), new ScreenMockupRequest(true));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<AttachmentDto>()).ShouldNotBeNull().ScreenMockup.ShouldBeTrue();
    }

    private ProjectEventWatch Watch() => new(Host.Services.GetRequiredService<IProjectEvents>(), SeedIds.Projects.Ship);

    private static string MarkUrl(AttachmentDto attachment) => $"api/attachments/{attachment.Id}/screen-mockup";

    private async Task<AttachmentDto> UploadAsync(string type, string name, string contentType)
    {
        Guid item;
        await using (var connection = await OpenDatabaseAsync())
        {
            item = await ScreenMockupFeatures.InsertAsync(connection, type);
        }

        return await AttachmentUploads.UploadAsync(Client, ScreenMockupFeatures.UploadUrl(item), name, contentType, ScreenMockupFeatures.Picture);
    }

    private Task<List<AttachmentDto>> ListAsync(Guid workItemId) => AttachmentWire.GetAsync<List<AttachmentDto>>(Api, ScreenMockupFeatures.UploadUrl(workItemId));
}
