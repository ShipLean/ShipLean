using System.Text.Json;
using ShipLean.TestSupport;

namespace ShipLean.AcceptanceTests.Lanes.DesignReview;

// SHIP-104's seeded design in its review frame: the injected bridge posts `ready` to its parent. The frame URL is opened top-level, where the page is
// its own parent, so the message comes back to the page itself; the listener is installed before any page script runs.
[TestFixture]
public class FrameTests : DesignReviewSeededTest
{
    private const string Listener = "window.__ready = []; window.addEventListener('message', e => { if (e.data && e.data.sl === 1) window.__ready.push(e.data.type); });";

    [Test]
    public async Task Frame_WhenLoaded_ShouldPostReady()
    {
        var minted = await Page.APIRequest.PostAsync(
            $"/api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104/frame?name=review.html&reopen=true",
            new APIRequestContextOptions { Headers = new Dictionary<string, string> { ["X-ShipLean-Client"] = "design-review-frame-test" } });
        minted.Ok.ShouldBeTrue(await minted.TextAsync());
        var baseUrl = JsonDocument.Parse(await minted.TextAsync()).RootElement.GetProperty("baseUrl").GetString();
        await Page.AddInitScriptAsync(Listener);

        await Page.GotoAsync(baseUrl + "review.html");

        await Page.WaitForFunctionAsync("() => window.__ready.includes('ready')");
        (await Page.EvaluateAsync<string[]>("() => window.__ready")).ShouldBe(["ready"]);
    }
}
