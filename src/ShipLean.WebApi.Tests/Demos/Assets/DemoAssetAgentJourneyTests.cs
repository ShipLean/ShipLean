using System.Net;
using Dapper;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Demos;
using ShipLean.WebApi.Tests.Mcp.DemoAssets;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// The whole Feature as an agent meets it, over a real server and database: the agent's tools over /mcp as the admin it works for, its shell commands as a plain client
// with nothing but the address (no cookie, no bearer token), and the admin's page edits over the page's own route. A project of its own for each test.
[TestFixture]
public partial class DemoAssetAgentJourneyTests : DemoAssetToolFixture
{
    private static readonly Regex QuotedUrl = QuotedUrlPattern();

    private static readonly Regex AssetCommand = AssetCommandPattern();

    private string _baseUrl = string.Empty;

    // The links name the instance's address, as they do for an agent that follows them: the address of this host, so the whole address is fetched as it is.
    [OneTimeSetUp]
    public async Task PointLinksAtThisHost()
    {
        await using var connection = await OpenDatabaseAsync();
        _baseUrl = await connection.QuerySingleAsync<string>("SELECT base_url FROM instance_settings");
        await connection.ExecuteAsync("UPDATE instance_settings SET base_url = @baseUrl", new { baseUrl = Host.BaseUrl });
    }

    [OneTimeTearDown]
    public async Task RestoreBaseUrl()
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE instance_settings SET base_url = @baseUrl", new { baseUrl = _baseUrl });
    }

    // The real sprint demo prompt, over a sprint with its data named by a double.
    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.RemoveAll<ISprintDemoData>();
        services.AddScoped<ISprintDemoData, SprintNamedDemoData>();
    };

    [GeneratedRegex(@"curl --fail -sS -o (asset-\d+\.[a-z0-9]+) '([^']+)'")]
    private static partial Regex AssetCommandPattern();

    [GeneratedRegex("'([^']+)'")]
    private static partial Regex QuotedUrlPattern();

    // What an agent's shell does with a command: it takes the address in single quotes and fetches it with nothing else.
    private static async Task<(HttpStatusCode Status, byte[] Bytes)> FetchAsync(string command)
    {
        using var plain = new HttpClient();
        using var response = await plain.GetAsync(QuotedUrl.Match(command).Groups[1].Value);
        return (response.StatusCode, await response.Content.ReadAsByteArrayAsync());
    }

    private static async Task SendFileAsync(string uploadUrl, byte[] bytes)
    {
        using var plain = new HttpClient();
        using var response = await plain.PutAsync(uploadUrl, new ByteArrayContent(bytes));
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

    [Test]
    public async Task CreateSprintDemo_WhenTheProjectHasAMusicAndAVoice_ShouldGiveLinksThatReturnEachAssetsBytes()
    {
        await using var database = await OpenDatabaseAsync();
        var (project, _, sprint) = await DemoRunCalls.ArrangeAsync(database, Api);
        byte[] voiceBytes = [9, 8, 7, 6, 5];
        byte[] musicBytes = [1, 2, 3, 4, 5, 6, 7, 8];
        var blobs = Host.Services.GetRequiredService<IBlobStore>();
        await new DemoAssetBuilder(project.Id).WithName("Journey music").OfKind(DemoAssetKind.Music).WithNote("Suits sprint demos.").WithFile("bed.mp3", "audio/mpeg", musicBytes).InsertAsync(database, blobs);
        await new DemoAssetBuilder(project.Id).WithName("Narrator voice").OfKind(DemoAssetKind.Voice).WithNote("For anna.").WithFile("narrator.safetensors", "application/octet-stream", voiceBytes).InsertAsync(database, blobs);

        var reply = await CallAsync("create_sprint_demo", project, $$"""{"sprint":"{{sprint}}"}""");

        reply.IsToolError().ShouldBeFalse(reply.Body);
        var commands = AssetCommand.Matches(string.Join("\n", reply.Texts())).Select(m => (File: m.Groups[1].Value, Url: m.Groups[2].Value)).ToList();
        commands.Select(c => c.File).ShouldBe(["asset-1.safetensors", "asset-2.mp3"]);
        using var plain = new HttpClient();
        (await plain.GetByteArrayAsync(commands[0].Url)).ShouldBe(voiceBytes);
        (await plain.GetByteArrayAsync(commands[1].Url)).ShouldBe(musicBytes);
    }
}
