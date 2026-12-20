using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Mcp.DemoAssets;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// The whole Feature as an agent meets it, over a real server and database: the agent's tools over /mcp as the admin it works for, its shell commands as a plain client
// with nothing but the address (no cookie, no bearer token), and the admin's page edits over the page's own route. A project of its own for each test.
[TestFixture]
public partial class DemoAssetAgentJourneyTests : DemoAssetToolFixture
{
    private static readonly Regex QuotedUrl = QuotedUrlPattern();

    [GeneratedRegex("'([^']+)'")]
    private static partial Regex QuotedUrlPattern();

    // What an agent's shell does with a command: it takes the address in single quotes and fetches it with nothing else.
    private async Task<(HttpStatusCode Status, byte[] Bytes)> FetchAsync(string command)
    {
        var address = new Uri(QuotedUrl.Match(command).Groups[1].Value);
        using var plain = Host.CreateClient();
        using var response = await plain.GetAsync(address.PathAndQuery);
        return (response.StatusCode, await response.Content.ReadAsByteArrayAsync());
    }

    private async Task SendFileAsync(string uploadUrl, byte[] bytes)
    {
        using var plain = Host.CreateClient();
        using var response = await plain.PutAsync(new Uri(uploadUrl).PathAndQuery, new ByteArrayContent(bytes));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private async Task<JsonElement> AssetNamedAsync(ArrangedProject project, string name)
    {
        var list = await OkAsync("demo_assets", project, "{}");
        return list.GetProperty("assets").EnumerateArray().Single(a => a.GetProperty("name").GetString() == name).Clone();
    }

    [Test]
    public async Task Agent_WhenSavingAnAssetThroughTheLinks_ShouldListItAndFetchTheSameBytes()
    {
        var project = await ProjectAsync();
        byte[] bytes = [82, 73, 70, 70, 9, 8, 7, 6, 5, 4, 3, 2, 1];

        var saved = await OkAsync("save_demo_asset", project, """{"name":"Journey bed","kind":"music","when_to_use":"Under a voice.","source":"Own work","file_name":"bed.mp3","content_type":"audio/mpeg"}""");
        saved.GetProperty("saved").GetBoolean().ShouldBeFalse();
        (await FilesAsync(project)).ShouldBeEmpty();
        await SendFileAsync(saved.GetProperty("upload_url").GetString()!, bytes);

        var asset = await AssetNamedAsync(project, "Journey bed");
        (asset.GetProperty("kind").GetString(), asset.GetProperty("when_to_use").GetString(), asset.GetProperty("source").GetString(), asset.GetProperty("content_type").GetString(), asset.GetProperty("size_bytes").GetInt64())
            .ShouldBe(("music", "Under a voice.", "Own work", "audio/mpeg", bytes.Length));
        var (status, fetched) = await FetchAsync(asset.GetProperty("command").GetString()!);
        status.ShouldBe(HttpStatusCode.OK);
        fetched.ShouldBe(bytes);
    }

    [Test]
    public async Task Agent_WhenTheFileIsReplacedOnThePage_ShouldGet404OnTheOldLinkAndTheNewFileFromANewList()
    {
        var project = await ProjectAsync();
        byte[] oldBytes = [1, 1, 1, 1];
        byte[] newBytes = [2, 2, 2, 2, 2, 2];
        var (assetId, _) = await ArrangeAsync(project, a => a.WithName("Journey swap").OfKind(DemoAssetKind.Music).WithFile("swap.mp3", "audio/mpeg", oldBytes));
        var oldCommand = (await AssetNamedAsync(project, "Journey swap")).GetProperty("command").GetString()!;
        (await FetchAsync(oldCommand)).Bytes.ShouldBe(oldBytes);

        using var form = new MultipartFormDataContent
        {
            { new StringContent("Journey swap"), "name" },
            { new StringContent("music"), "kind" },
            { new StringContent(string.Empty), "whenToUse" },
            { new StringContent(string.Empty), "source" },
        };
        var file = new ByteArrayContent(newBytes);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("audio/mpeg");
        form.Add(file, "file", "swap2.mp3");
        using var request = new HttpRequestMessage(HttpMethod.Put, $"api/projects/{project.Id}/demo-assets/{assetId}") { Content = form };
        request.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        request.Headers.Add(TestAuthentication.UserHeader, TestUser.Joel.Id.ToString());
        using (var response = await Client.SendAsync(request))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        }

        (await FetchAsync(oldCommand)).Status.ShouldBe(HttpStatusCode.NotFound);
        var asset = await AssetNamedAsync(project, "Journey swap");
        asset.GetProperty("file").GetString().ShouldBe("swap2.mp3");
        var (status, fetched) = await FetchAsync(asset.GetProperty("command").GetString()!);
        status.ShouldBe(HttpStatusCode.OK);
        fetched.ShouldBe(newBytes);
    }
}
