using Microsoft.Playwright;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Agents;
using ShipLean.TestSupport.Cursor;

namespace ShipLean.AcceptanceTests.Journeys.Agents;

// An instance admin has a Cursor connection whose API origin is a FakeCursorServer on a loopback socket (the form has no origin field, so it is
// created through the API; http on loopback is allowed). Instance settings > Agents shows the Cursor row, Test connection lists the models and
// mints a token on the fake, a refusal shows its reason, and an edit keeps the saved origin and key. Screenshots go to ShotsFolder when set.
[TestFixture]
public class CursorConnectionJourneyTests : CursorJourneyTest
{
    private const int TallHeight = 1600;

    private static readonly string? ShotsFolder = Environment.GetEnvironmentVariable("SHIPLEAN_SHOTS_FOLDER");

    // One shot with nothing hovered and no transition caught half way. The shell scrolls inside a container, so a shot is of a locator.
    private async Task ShotAsync(string name, ILocator target)
    {
        await Page.Mouse.MoveAsync(0, 0);
        await target.ScreenshotAsync(new LocatorScreenshotOptions { Path = Path.Combine(ShotsFolder!, name + ".png"), Animations = ScreenshotAnimations.Disabled });
    }

    // Light and dark at the desktop size, then the phone in its own pass: the page is opened at 390x844 and brought to the same state by
    // arrive, because resizing across the breakpoint remounts the page and drops the state. Does nothing when no shots folder is set.
    private async Task ShotsAsync(string name, ILocator target, Func<Task> arrive)
    {
        if (ShotsFolder is null)
        {
            return;
        }
        Directory.CreateDirectory(ShotsFolder);
        // The shell scrolls inside a container, so a shot only holds what the viewport shows: make it tall enough for the whole panel.
        var size = Page.ViewportSize!;
        await Page.SetViewportSizeAsync(size.Width, TallHeight);
        await ShotAsync($"{name}-light", target);
        await Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark });
        await ShotAsync($"{name}-dark", target);
        await Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Light });
        await Page.SetViewportSizeAsync(390, TallHeight);
        await new InstanceAgentsScreen(Page).OpenAsync();
        await arrive();
        await ShotAsync($"{name}-phone", target);
        await Page.SetViewportSizeAsync(size.Width, size.Height);
        await new InstanceAgentsScreen(Page).OpenAsync();
    }

    private static async Task TestAsync(InstanceAgentsScreen agents)
    {
        var row = agents.Row("Cursor fake");
        await InstanceAgentsScreen.TestConnection(row).ClickAsync();
        await InstanceAgentsScreen.TestResult(row).WaitForAsync();
    }

    [Test]
    public async Task CursorConnection_WhenOriginPointsAtTheFake_ShouldTestRefuseAndEdit()
    {
        // Arrange: a Cursor connection whose API origin is the fake. Creating it checks the key by listing models on the fake.
        await using var cursor = await FakeCursorServer.StartAsync();
        var issued = await ApiAsync("POST", "/api/instance/agent-connections", new
        {
            name = "Cursor fake",
            receiverUrl = "ignored",
            type = "cursor-cloud",
            apiKey = ApiKey,
            cursor = new { apiOrigin = cursor.Url, auth = "serviceAccount", autoCreatePr = true, demoCapable = false, maxLiveSessionsPerProject = 5 },
        });
        var connectionId = issued.GetProperty("connection").GetProperty("id").GetString()!;
        cursor.Received.ShouldContain(r => r.Route == CursorWire.ListModels && r.Bearer == ApiKey);

        // 1. The row says what it is: a Cursor connection at the fake's origin, with the last four characters of the key.
        var agents = new InstanceAgentsScreen(Page);
        await agents.OpenAsync();
        var row = agents.Row("Cursor fake");
        await Expect(row).ToHaveCountAsync(1);
        await Expect(InstanceAgentsScreen.Endpoint(row)).ToContainTextAsync(new Uri(cursor.Url).Authority);
        await Expect(InstanceAgentsScreen.ApiKeyLast4(row)).ToContainTextAsync(ApiKey[^4..]);
        await Expect(InstanceAgentsScreen.Limit(row)).ToContainTextAsync("5");
        await ShotsAsync("a1-row", agents.Panel, () => Task.CompletedTask);

        // 2. Test connection lists the models and mints a token for Joel on the fake.
        await InstanceAgentsScreen.TestConnection(row).ClickAsync();
        await Expect(InstanceAgentsScreen.TestResult(row)).ToContainTextAsync("Answered 200 OK");
        cursor.Received.ShouldContain(r => r.Route == CursorWire.MintSubToken && r.Bearer == ApiKey);
        await ShotsAsync("a4-test-reached", agents.Panel, () => TestAsync(agents));

        // 3. Cursor refuses the token: the row shows a red reason, not an all-clear.
        cursor.Answer(CursorWire.MintSubToken, 403, CursorWire.ErrorBody);
        await InstanceAgentsScreen.TestConnection(row).ClickAsync();
        await Expect(InstanceAgentsScreen.TestResult(row)).ToContainTextAsync("must be an active member of the Cursor team");
        await ShotsAsync("a5-test-refused", agents.Panel, () => TestAsync(agents));

        // 4. Edit: the form opens on the saved connection with its key hidden; a new live-session limit is saved and the origin is kept.
        await InstanceAgentsScreen.Edit(row).ClickAsync();
        await Expect(agents.FormMaxLive).ToBeVisibleAsync();
        await Expect(agents.FormKeySaved).ToBeVisibleAsync();
        await ShotsAsync("a2-edit-form", agents.Panel, async () =>
        {
            await InstanceAgentsScreen.Edit(agents.Row("Cursor fake")).ClickAsync();
            await agents.FormMaxLive.WaitForAsync();
        });

        // The shots (when taken) reopened the page, which closes the form, and without shots the form is still open on the row's place: reopen the page either way.
        await agents.OpenAsync();
        await InstanceAgentsScreen.Edit(agents.Row("Cursor fake")).ClickAsync();
        await agents.FormMaxLive.FillAsync("3");
        await Page.RunAndWaitForApiAsync($"/api/instance/agent-connections/{connectionId}", "PUT", () => agents.FormSave.ClickAsync());
        await Expect(InstanceAgentsScreen.Limit(agents.Row("Cursor fake"))).ToContainTextAsync("3");
        await Expect(InstanceAgentsScreen.Endpoint(agents.Row("Cursor fake"))).ToContainTextAsync(new Uri(cursor.Url).Authority);
    }
}
