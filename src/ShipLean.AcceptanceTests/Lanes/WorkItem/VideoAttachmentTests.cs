using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Feature;
using ShipLean.Contracts;
using ShipLean.TestSupport;

namespace ShipLean.AcceptanceTests.Lanes.WorkItem;

// A video attachment opens on its own page and plays there (SHIP-2486): the real server, the built bundle, the 8-second fixture.
[TestFixture]
public class VideoAttachmentTests : SeededAcceptanceTest
{
    private const string PlayedPast = """
        (video) => new Promise((resolve) => {
          const check = () => video.currentTime > 0.2;
          if (check()) { resolve(true); return; }
          video.addEventListener('timeupdate', function onTime() {
            if (check()) { video.removeEventListener('timeupdate', onTime); resolve(true); }
          });
        })
        """;

    [Test]
    public async Task Video_WhenOpenedByItsLink_ShouldPlayInThePage()
    {
        var added = await UploadVideoAsync();
        var attachment = new AttachmentPage(Page);

        await attachment.OpenVideoAsync("SHIP", "SHIP-101", added.GetProperty("id").GetGuid());

        await Expect(attachment.VideoDownload).ToHaveAttributeAsync("href", added.GetProperty("downloadUrl").GetString()!);
        await Expect(attachment.VideoLength).ToHaveTextAsync(new Regex("^0:0[78]$"));
        // A click on the player plays it (a user gesture, so the browser allows sound); the skin's play button covers the <video>.
        await attachment.VideoPlayer.ClickAsync();
        (await attachment.VideoElement.EvaluateAsync<bool>(PlayedPast)).ShouldBeTrue();
    }

    [Test]
    public async Task Video_WhenOpenedOnAPhone_ShouldPassTouchRules()
    {
        var added = await UploadVideoAsync();
        var attachment = new AttachmentPage(Page);
        await Page.SetViewportSizeAsync(390, 844);

        await attachment.OpenVideoAsync("SHIP", "SHIP-101", added.GetProperty("id").GetGuid());

        await Expect(attachment.VideoScreen).ToBeVisibleAsync();
        (await TouchRules.ViolationsAsync(Page)).ShouldBeEmpty();
    }

    private async Task<JsonElement> UploadVideoAsync()
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DemoFixtures", "demo-fixture.mp4"));
        var response = await Page.APIRequest.PostAsync($"/api/work-items/{SeedIds.WorkItems.Ship101}/attachments", new APIRequestContextOptions
        {
            Headers = new Dictionary<string, string> { [ClientHeader.Name] = "acceptance-test" },
            Multipart = Page.APIRequest.CreateFormData().Set("file", new FilePayload { Name = "demo-fixture.mp4", MimeType = "video/mp4", Buffer = bytes }),
        });
        response.Ok.ShouldBeTrue(await response.TextAsync());
        return await response.JsonAsync() ?? throw new InvalidOperationException("The upload answered no body.");
    }
}
