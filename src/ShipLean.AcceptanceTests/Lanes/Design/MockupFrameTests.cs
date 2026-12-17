using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Design;

// SHIP-104's seeded page in the viewer's sandboxed iframe: it renders, runs its script and loads its sibling files by name, and it can't reach the app.
[TestFixture]
public class MockupFrameTests : DesignSeededTest
{
    private const string ScriptRan = "() => document.body.dataset.scripted === 'yes'";

    private async Task<IFrame> OpenFrameAsync()
    {
        await Page.GotoAsync(DesignShell.MockupPath("SHIP", "SHIP-104"));
        var iframe = Page.GetByTestId(DesignTestIds.MockupFrame);
        await Expect(iframe).ToBeVisibleAsync();
        var frame = (await (await iframe.ElementHandleAsync()).ContentFrameAsync())!;
        await Expect(frame.GetByTestId("mockup-seed-heading")).ToBeVisibleAsync();
        return frame;
    }

    [Test]
    public async Task Viewer_WhenShip104Opened_ShouldRenderTheSeededPageInTheSandbox()
    {
        var frame = await OpenFrameAsync();

        await Expect(frame.GetByTestId("mockup-seed-heading")).ToHaveTextAsync("Dashboard widgets");
        await frame.WaitForFunctionAsync(ScriptRan);
        await frame.WaitForFunctionAsync("() => [...document.images].some(i => i.src.includes('dashboard-light') && i.naturalWidth > 0)");
    }

    [Test]
    public async Task Viewer_FrameScript_ShouldNotReadTheAppCookies()
    {
        var frame = await OpenFrameAsync();

        var cookie = await frame.EvaluateAsync<string>("() => { try { return document.cookie; } catch (e) { return 'throws'; } }");
        var parent = await frame.EvaluateAsync<string>("() => { try { return window.parent.document.title; } catch (e) { return 'throws'; } }");

        (cookie is "" or "throws").ShouldBeTrue();
        parent.ShouldBe("throws");
    }
}
