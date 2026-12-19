using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Auth;

namespace ShipLean.WebApi.Tests.WorkItemDetails.Attachments;

// POST api/attachments/{id}/frame: an HTML attachment on any work item gets the Design viewer's frame, and the page is then served
// in the mock-up sandbox with no cookie. SHIP has Design off here: the page doesn't depend on it.
[TestFixture]
public class AttachmentFrameApiTests : ApiFixture
{
    private const string Page = """<!doctype html><html><body><h1 data-testid="how-heading">How it could work</h1></body></html>""";

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [OneTimeSetUp]
    public async Task TurnDesignOff()
    {
        await using var connection = await OpenDatabaseAsync();
        await ProjectDesign.SetEnabledAsync(connection, SeedIds.Projects.Ship, enabled: false);
    }

    // On the story SHIP-151 unless another item is named.
    private Task<AttachmentDto> UploadAsync(string name, string contentType, string text, Guid? itemId = null)
        => AttachmentUploads.UploadAsync(Client, $"api/work-items/{itemId ?? SeedIds.WorkItems.Ship151}/attachments", name, contentType, System.Text.Encoding.UTF8.GetBytes(text));

    private async Task<HttpResponseMessage> GetWithoutCookieAsync(string url)
    {
        using var anonymous = AuthClient.Create(Host, sendClientHeader: false);
        return await anonymous.GetAsync(url);
    }

    [Test]
    public async Task Frame_WhenMemberOpensHtmlOnAStory_ShouldReturnAttachmentItemAndFrame()
    {
        var added = await UploadAsync("how-it-could-work.html", "text/html", Page);

        var view = await AttachmentWire.PostAsync<AttachmentFrameDto>(Api, $"api/attachments/{added.Id}/frame");

        view.Attachment.Id.ShouldBe(added.Id);
        view.WorkItem.Id.ShouldBe(SeedIds.WorkItems.Ship151);
        view.WorkItem.Key.ShouldBe("SHIP-151");
        view.Frame.BaseUrl.ShouldStartWith("/api/mockups/");
        view.Frame.BaseUrl.ShouldEndWith("/");
    }

    [Test]
    public async Task Frame_WhenPageServed_ShouldBeInlineHtmlUnderTheMockupSandbox()
    {
        var added = await UploadAsync("served.html", "text/html", Page);
        var view = await AttachmentWire.PostAsync<AttachmentFrameDto>(Api, $"api/attachments/{added.Id}/frame");

        using var response = await GetWithoutCookieAsync(view.Frame.BaseUrl + Uri.EscapeDataString(added.Name));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.ToString().ShouldBe("text/html; charset=utf-8");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("inline");
        response.Headers.GetValues("Content-Security-Policy").ShouldBe(["sandbox allow-scripts; frame-ancestors 'self'"]);
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
        response.Headers.Contains("X-Frame-Options").ShouldBeFalse();
        (await response.Content.ReadAsStringAsync()).ShouldContain("how-heading");
    }

    [Test]
    public async Task Frame_WhenPageServed_ShouldNotServeAnotherItemsFile()
    {
        var added = await UploadAsync("scoped.html", "text/html", Page);
        var elsewhere = await UploadAsync("elsewhere.css", "text/css", "body {}", SeedIds.WorkItems.Ship153);
        var view = await AttachmentWire.PostAsync<AttachmentFrameDto>(Api, $"api/attachments/{added.Id}/frame");

        using var response = await GetWithoutCookieAsync(view.Frame.BaseUrl + Uri.EscapeDataString(elsewhere.Name));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Frame_WhenOpened_ShouldTrackOneViewWithKindHtml()
    {
        var added = await UploadAsync("tracked.html", "text/html", Page);
        Recorder.Clear();

        using var response = await Api.PostJsonAsync($"api/attachments/{added.Id}/frame");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var tracked = Recorder.Events.Where(e => e.Name == UsageEventNames.AttachmentViewed).ShouldHaveSingleItem();
        tracked.Properties[UsageProps.AttachmentKind].ShouldBe("html");
    }

    [Test]
    public async Task Frame_WhenAttachmentIsNotHtml_ShouldBeNotHtml()
    {
        var added = await UploadAsync("notes.txt", "text/plain", "plain notes");

        using var response = await Api.PostJsonAsync($"api/attachments/{added.Id}/frame");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest)).Code.ShouldBe(ApiErrorCodes.NotHtml);
    }

    [Test]
    public async Task Frame_WhenNotMember_ShouldBeNotFound()
    {
        var added = await UploadAsync("private.html", "text/html", Page);

        using var response = await Api.ActingAs(TestUser.Kai).PostJsonAsync($"api/attachments/{added.Id}/frame");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task Frame_WhenArchived_ShouldBeNotFound()
    {
        var added = await UploadAsync("gone.html", "text/html", Page);
        (await Api.PostJsonAsync($"api/attachments/{added.Id}/archive")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var response = await Api.PostJsonAsync($"api/attachments/{added.Id}/frame");

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }
}
