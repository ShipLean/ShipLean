using System.Text.Json;
using Microsoft.Playwright;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Agents;
using ShipLean.TestSupport.Cursor;

namespace ShipLean.AcceptanceTests.Journeys.Agents;

// An instance admin has a Cursor connection whose API origin is a FakeCursorServer on a loopback socket (the form has no origin field, so it is
// created through the API; http on loopback is allowed). Instance settings > Agents shows the Cursor row, Test connection lists the models and
// mints a token on the fake, a refusal shows its reason, and an edit keeps the saved origin and key. Screenshots go to ShotsFolder when set.
[TestFixture]
public class CursorConnectionJourneyTests : SeededAcceptanceTest
{
    private const string ApiKey = "crsr_test_key_0001";

    private static readonly Dictionary<string, string> Client = new() { ["X-ShipLean-Client"] = "cursor-connection-journey" };

    private static readonly string? ShotsFolder = Environment.GetEnvironmentVariable("SHIPLEAN_SHOTS_FOLDER");

    private async Task<JsonElement> ApiAsync(string method, string path, object? body = null)
    {
        var options = new APIRequestContextOptions { Method = method, Headers = Client, DataObject = body };
        var response = await Page.Context.APIRequest.FetchAsync(path, options);
        var text = await response.TextAsync();
        response.Ok.ShouldBeTrue(text);
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task ShotAsync(string name)
    {
        if (ShotsFolder is null)
        {
            return;
        }
        Directory.CreateDirectory(ShotsFolder);
        await Page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(ShotsFolder, name + ".png"), FullPage = true });
    }

    private async Task ShotsAsync(string name)
    {
        await ShotAsync($"{name}-light");
        await Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark });
        await ShotAsync($"{name}-dark");
        await Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Light });
        var size = Page.ViewportSize!;
        await Page.SetViewportSizeAsync(390, 844);
        await ShotAsync($"{name}-phone");
        await Page.SetViewportSizeAsync(size.Width, size.Height);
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
        await ShotsAsync("a1-row");

        // 2. Test connection lists the models and mints a token for Joel on the fake.
        await InstanceAgentsScreen.TestConnection(row).ClickAsync();
        await Expect(InstanceAgentsScreen.TestResult(row)).ToContainTextAsync("200");
        cursor.Received.ShouldContain(r => r.Route == CursorWire.MintSubToken && r.Bearer == ApiKey);
        await ShotsAsync("a4-test-reached");

        // 3. Cursor refuses the token: the row shows a red reason, not an all-clear.
        cursor.Answer(CursorWire.MintSubToken, 403, CursorWire.ErrorBody);
        await InstanceAgentsScreen.TestConnection(row).ClickAsync();
        await Expect(InstanceAgentsScreen.TestResult(row)).ToContainTextAsync("must be an active member of the Cursor team");
        await ShotsAsync("a5-test-refused");

        // 4. Edit: the form opens on the saved connection with its key hidden; a new live-session limit is saved and the origin is kept.
        await row.GetByTestId(ShipLean.TestSupport.TestIds.SettingsTestIds.AgentsEdit).ClickAsync();
        await Expect(agents.FormMaxLive).ToBeVisibleAsync();
        await Expect(agents.FormKeySaved).ToBeVisibleAsync();
        await ShotsAsync("a2-edit-form");

        // The phone shot resized the page, which resets the open form: reopen it for the edit itself.
        await agents.OpenAsync();
        await agents.Row("Cursor fake").GetByTestId(ShipLean.TestSupport.TestIds.SettingsTestIds.AgentsEdit).ClickAsync();
        await agents.FormMaxLive.FillAsync("3");
        await Page.RunAndWaitForApiAsync($"/api/instance/agent-connections/{connectionId}", "PUT", () => agents.FormSave.ClickAsync());
        await Expect(InstanceAgentsScreen.Limit(agents.Row("Cursor fake"))).ToContainTextAsync("3");
        await Expect(InstanceAgentsScreen.Endpoint(agents.Row("Cursor fake"))).ToContainTextAsync(new Uri(cursor.Url).Authority);
    }
}
