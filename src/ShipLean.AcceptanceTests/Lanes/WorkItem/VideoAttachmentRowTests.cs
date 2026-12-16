using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.WorkItem;

// A video in an item's attachment list opens its page instead of downloading.
[TestFixture]
public class VideoAttachmentRowTests : SeededAcceptanceTest
{
    private static readonly string FixturePath = Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DemoFixtures", "demo-fixture.mp4");

    [Test]
    public async Task VideoRow_WhenClicked_ShouldOpenTheVideoPage()
    {
        var screen = new WorkItemScreen(Page);
        var id = await UploadVideoAsTomAsync(SeedIds.WorkItems.Ship151, "walkthrough.mp4");
        await screen.OpenAsync("SHIP", "SHIP-151");

        await Page.GetByTestId(WorkItemTestIds.AttachmentPlay).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"/attachments/{id}$"));
        await Expect(Page.GetByTestId(AttachmentTestIds.VideoScreen)).ToBeVisibleAsync();
    }

    private async Task<Guid> UploadVideoAsTomAsync(Guid itemId, string name)
    {
        using var handler = new HttpClientHandler { CookieContainer = new System.Net.CookieContainer() };
        using var http = new HttpClient(handler) { BaseAddress = new Uri(BaseUrl) };
        http.DefaultRequestHeaders.Add("X-ShipLean-Client", "teammate-client");
        using var login = await http.PostAsJsonAsync("/api/auth/login", new { email = TestUser.Tom.Email, password = TestUser.Tom.Password });
        login.EnsureSuccessStatusCode();
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(await File.ReadAllBytesAsync(FixturePath));
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("video/mp4");
        form.Add(file, "file", name);
        using var posted = await http.PostAsync($"/api/work-items/{itemId}/attachments", form);
        posted.EnsureSuccessStatusCode();
        var created = await posted.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        return created.GetProperty("id").GetGuid();
    }
}
