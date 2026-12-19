using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Feature;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.Contracts;
using ShipLean.TestSupport;

namespace ShipLean.AcceptanceTests.Lanes.WorkItem;

// An HTML attachment opens on its own page, rendered in the Design tab's sandboxed iframe, and still downloads from there.
[TestFixture]
public class HtmlAttachmentTests : SeededAcceptanceTest
{
    private const string Name = "how-it-could-work.html";

    private const string Html = """
        <!doctype html>
        <html><body>
        <h1 data-testid="how-heading">How it could work</h1>
        <script>document.body.dataset.scripted = 'yes';</script>
        </body></html>
        """;

    [Test]
    public async Task HtmlRow_WhenClickedOnAStory_ShouldRenderThePageInTheSandbox()
    {
        var id = await UploadAsync(SeedIds.WorkItems.Ship151);
        await new WorkItemScreen(Page).OpenAsync("SHIP", "SHIP-151");
        var attachment = new AttachmentPage(Page);

        await new SideRailPanel(Page).Opens.ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"/attachments/{id}$"));
        await Expect(attachment.HtmlName).ToHaveTextAsync(Name);
        await Expect(attachment.HtmlFrame).ToHaveAttributeAsync("sandbox", "allow-scripts");
        var frame = await attachment.HtmlContentAsync();
        await Expect(frame.GetByTestId("how-heading")).ToHaveTextAsync("How it could work");
        await frame.WaitForFunctionAsync("() => document.body.dataset.scripted === 'yes'");
    }

    [Test]
    public async Task HtmlRailItem_WhenClickedOnAFeature_ShouldOpenThePage()
    {
        var id = await UploadAsync(SeedIds.WorkItems.Ship101);
        await Page.GotoAsync(Links.WorkItem("SHIP", "SHIP-101"));
        var rail = new AttachmentsRailPanel(Page);

        await rail.OpenOf(Name).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"/attachments/{id}$"));
        var frame = await new AttachmentPage(Page).HtmlContentAsync();
        await Expect(frame.GetByTestId("how-heading")).ToBeVisibleAsync();
    }

    [Test]
    public async Task HtmlPage_WhenDownloadClicked_ShouldDownloadTheFile()
    {
        var id = await UploadAsync(SeedIds.WorkItems.Ship151);
        var attachment = new AttachmentPage(Page);
        await Page.GotoAsync($"{Links.WorkItem("SHIP", "SHIP-151")}/attachments/{id}");
        await Expect(attachment.HtmlScreen).ToBeVisibleAsync();

        var download = await Page.RunAndWaitForDownloadAsync(() => attachment.HtmlDownload.ClickAsync());

        download.SuggestedFilename.ShouldBe(Name);
        var path = await download.PathAsync();
        (await File.ReadAllTextAsync(path)).ShouldBe(Html);
    }

    [Test]
    public async Task HtmlPage_FrameScript_ShouldNotReadTheAppCookiesOrPage()
    {
        var id = await UploadAsync(SeedIds.WorkItems.Ship151);
        var attachment = new AttachmentPage(Page);
        await Page.GotoAsync($"{Links.WorkItem("SHIP", "SHIP-151")}/attachments/{id}");
        var frame = await attachment.HtmlContentAsync();
        await Expect(frame.GetByTestId("how-heading")).ToBeVisibleAsync();

        var cookie = await frame.EvaluateAsync<string>("() => { try { return document.cookie; } catch (e) { return 'throws'; } }");
        var parent = await frame.EvaluateAsync<string>("() => { try { return window.parent.document.title; } catch (e) { return 'throws'; } }");

        (cookie is "" or "throws").ShouldBeTrue();
        parent.ShouldBe("throws");
    }

    [Test]
    public async Task HtmlPage_WhenOpenedOnAPhone_ShouldPassTouchRules()
    {
        var id = await UploadAsync(SeedIds.WorkItems.Ship151);
        var attachment = new AttachmentPage(Page);
        await Page.SetViewportSizeAsync(390, 844);

        await Page.GotoAsync($"{Links.WorkItem("SHIP", "SHIP-151")}/attachments/{id}");

        await Expect(attachment.HtmlScreen).ToBeVisibleAsync();
        await Expect(attachment.HtmlDownload).ToBeVisibleAsync();
        (await TouchRules.ViolationsAsync(Page)).ShouldBeEmpty();
    }

    private async Task<Guid> UploadAsync(Guid itemId)
    {
        var response = await Page.APIRequest.PostAsync($"/api/work-items/{itemId}/attachments", new APIRequestContextOptions
        {
            Headers = new Dictionary<string, string> { [ClientHeader.Name] = "acceptance-test" },
            Multipart = Page.APIRequest.CreateFormData().Set("file", new FilePayload { Name = Name, MimeType = "text/html", Buffer = Encoding.UTF8.GetBytes(Html) }),
        });
        response.Ok.ShouldBeTrue(await response.TextAsync());
        var created = await response.JsonAsync() ?? throw new InvalidOperationException("The upload answered no body.");
        return created.GetProperty("id").GetGuid();
    }
}
