using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using Shouldly;

namespace ShipLean.WebApi.Tests.Demos;

// K5's non-YouTube demo routes, pinned over explicit fakes (DemoEndpointFakes), never over the stubs: every success body equals the pinned JSON in
// DtoFixtures/demos, and every error row has its status, code and field. One host for the class.
[TestFixture]
public class DemoEndpointShapeTests : ApiFixture
{
    private const string SafeCsp = "sandbox; default-src 'none'; style-src 'unsafe-inline'; img-src data:";

    private static readonly JsonSerializerOptions Wire = WireOptions();

    private static readonly string Sprint = SeedIds.Sprints.Sprint22.ToString();

    private static readonly string Project = SeedIds.Projects.Ship.ToString();

    private readonly DemoEndpointFakes _fakes = new();

    protected override Action<IServiceCollection>? ConfigureTestServices => _fakes.Install;

    [SetUp]
    public void ClearFakes() => _fakes.Clear();

    private static JsonSerializerOptions WireOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }

    private static JsonNode Pinned(string file, params string[] path)
    {
        var node = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "DtoFixtures", "demos", file)))!;
        return path.Aggregate(node, (current, step) => current[step]!);
    }

    private static T Dto<T>(JsonNode pinned) => pinned.Deserialize<T>(Wire)!;

    private static async Task<JsonNode> BodyOfAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, text);
        return JsonNode.Parse(text)!;
    }

    private static async Task<ApiError> ErrorOfAsync(HttpResponseMessage response, HttpStatusCode status) => await ApiClient.ReadApiErrorAsync(response, status);

    private static BlobContent Svg() => new(new MemoryStream(Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"/>")), "image/svg+xml");

    private Task<HttpResponseMessage> SendFileAsync(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path)
        {
            Content = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "file.bin" } },
        };
        request.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        return Api.Http.SendAsync(request);
    }

    [Test]
    public async Task GetDemo_ShouldMatchThePinnedShape()
    {
        var pinned = Pinned("sprint-demo-ready.json");
        _fakes.Demos.Get.Returns(Dto<SprintDemoDto>(pinned));

        using var response = await Api.GetAsync($"api/sprints/{Sprint}/demo");

        JsonNode.DeepEquals(await BodyOfAsync(response), pinned).ShouldBeTrue();
    }

    [Test]
    public async Task GetDemo_WhenMissing_ShouldBeNotFound()
    {
        _fakes.Demos.Get.Throws(ApiException.NotFound("That sprint doesn't exist."));

        using var response = await Api.GetAsync($"api/sprints/{Sprint}/demo");

        var error = await ErrorOfAsync(response, HttpStatusCode.NotFound);
        error.Code.ShouldBe(ApiErrorCodes.NotFound);
        error.Field.ShouldBe(null);
    }

    [Test]
    public async Task CreateDemo_ShouldMatchThePinnedShape()
    {
        var pinned = Pinned("sprint-demo-working.json");
        _fakes.Demos.Create.Returns(Dto<SprintDemoDto>(pinned));

        using var response = await Api.PostJsonAsync($"api/sprints/{Sprint}/demo");

        JsonNode.DeepEquals(await BodyOfAsync(response), pinned).ShouldBeTrue();
    }

    [Test]
    public async Task CreateDemo_WhenNoConnection_ShouldBeValidation()
    {
        _fakes.Demos.Create.Throws(ApiException.Validation("The project has no agent connection."));

        using var response = await Api.PostJsonAsync($"api/sprints/{Sprint}/demo");

        var error = await ErrorOfAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe(null);
    }

    [Test]
    public async Task CreateDemo_WhenLive_ShouldBeConflict()
    {
        _fakes.Demos.Create.Throws(ApiException.Conflict("A demo is already being made for this sprint."));

        using var response = await Api.PostJsonAsync($"api/sprints/{Sprint}/demo");

        var error = await ErrorOfAsync(response, HttpStatusCode.Conflict);
        error.Code.ShouldBe(ApiErrorCodes.Conflict);
        error.Field.ShouldBe(null);
    }

    [Test]
    public async Task Retry_WhenNotFailed_ShouldBeConflict()
    {
        _fakes.Demos.Retry.Throws(ApiException.Conflict("The YouTube upload hasn't failed."));

        using var response = await Api.PostJsonAsync($"api/sprints/{Sprint}/demo/youtube/retry");

        var error = await ErrorOfAsync(response, HttpStatusCode.Conflict);
        error.Code.ShouldBe(ApiErrorCodes.Conflict);
        error.Field.ShouldBe(null);
    }

    [Test]
    public async Task GetSettings_ShouldMatchThePinnedShape()
    {
        var pinned = Pinned("project-demo-settings-branded.json");
        _fakes.Settings.Get.Returns(Dto<ProjectDemoSettingsDto>(pinned));

        using var response = await Api.GetAsync($"api/projects/{Project}/demo-settings");

        JsonNode.DeepEquals(await BodyOfAsync(response), pinned).ShouldBeTrue();
    }

    [Test]
    public async Task PutSettings_WhenAutomaticBlocked_ShouldNameTheField()
    {
        _fakes.Settings.Save.Throws(ApiException.Validation("Automatic demos need an agent connection.", "automatic"));

        using var response = await Api.PutJsonAsync($"api/projects/{Project}/demo-settings", new { automatic = true, environment = "" });

        var error = await ErrorOfAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("automatic");
    }

    [Test]
    public async Task PutSettings_WhenEnvironmentTooLong_ShouldNameTheField()
    {
        _fakes.Settings.Save.Throws(ApiException.Validation("The environment is too long.", "environment"));

        using var response = await Api.PutJsonAsync($"api/projects/{Project}/demo-settings", new { automatic = false, environment = new string('x', 4001) });

        var error = await ErrorOfAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("environment");
    }

    [Test]
    public async Task GetLogo_ShouldCarryTheSafeHeaders()
    {
        var branded = Dto<ProjectDemoSettingsDto>(Pinned("project-demo-settings-branded.json")).Brand;
        _fakes.Brand.OpenLogo.Returns(Svg);
        _fakes.Brand.Read.Returns(branded);

        using var current = await Api.GetAsync($"api/projects/{Project}/demo-brand/logo?v=3");
        using var older = await Api.GetAsync($"api/projects/{Project}/demo-brand/logo?v=2");

        current.StatusCode.ShouldBe(HttpStatusCode.OK);
        current.Content.Headers.ContentType!.MediaType.ShouldBe("image/svg+xml");
        current.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        current.Headers.GetValues("Cross-Origin-Resource-Policy").ShouldBe(["same-origin"]);
        current.Headers.GetValues("Content-Security-Policy").Single().ShouldStartWith(SafeCsp);
        current.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("inline");
        current.Headers.CacheControl!.ToString().ShouldBe("max-age=31536000, private, immutable");
        older.Headers.CacheControl!.ToString().ShouldBe("no-cache, private");
    }

    [Test]
    public async Task GetLogo_WhenNone_ShouldBeNotFound()
    {
        _fakes.Brand.OpenLogo.Throws(ApiException.NotFound("This project has no logo."));

        using var response = await Api.GetAsync($"api/projects/{Project}/demo-brand/logo");

        var error = await ErrorOfAsync(response, HttpStatusCode.NotFound);
        error.Code.ShouldBe(ApiErrorCodes.NotFound);
        error.Field.ShouldBe(null);
    }

    [Test]
    public async Task PutLogo_ShouldMatchTheBrandShape()
    {
        var pinned = Pinned("project-demo-settings-branded.json", "brand");
        _fakes.LogoUpload.Replace.Returns(Dto<ProjectDemoBrandDto>(pinned));

        using var response = await SendFileAsync(HttpMethod.Put, $"api/projects/{Project}/demo-brand/logo");

        JsonNode.DeepEquals(await BodyOfAsync(response), pinned).ShouldBeTrue();
    }

    [Test]
    public async Task PutLogo_WhenRefused_ShouldNameTheField()
    {
        _fakes.LogoUpload.Replace.Throws(ApiException.Validation("A logo must be a PNG, JPEG, WebP or SVG image.", "logo"));

        using var response = await SendFileAsync(HttpMethod.Put, $"api/projects/{Project}/demo-brand/logo");

        var error = await ErrorOfAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("logo");
    }

    [Test]
    public async Task DeleteLogo_ShouldMatchTheBrandShape()
    {
        var pinned = Pinned("project-demo-settings.json", "brand");
        _fakes.Brand.RemoveLogo.Returns(Dto<ProjectDemoBrandDto>(pinned));

        using var response = await Api.DeleteAsync($"api/projects/{Project}/demo-brand/logo");

        JsonNode.DeepEquals(await BodyOfAsync(response), pinned).ShouldBeTrue();
    }

    [Test]
    public async Task PutTokens_ShouldMatchTheBrandShape()
    {
        var pinned = Pinned("project-demo-settings-branded.json", "brand");
        _fakes.Brand.SaveTokens.Returns(Dto<ProjectDemoBrandDto>(pinned));

        using var response = await Api.PutJsonAsync($"api/projects/{Project}/demo-brand/tokens", new { tokens = "--color-accent: #c2410c;" });

        JsonNode.DeepEquals(await BodyOfAsync(response), pinned).ShouldBeTrue();
    }

    [Test]
    public async Task PutTokens_WhenRefused_ShouldNameTheField()
    {
        _fakes.Brand.SaveTokens.Throws(ApiException.Validation("Line 2: url() isn't allowed.", "tokens"));

        using var response = await Api.PutJsonAsync($"api/projects/{Project}/demo-brand/tokens", new { tokens = "--color-bg: url(x);" });

        var error = await ErrorOfAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("tokens");
        error.Error.ShouldContain("Line 2");
    }

    [Test]
    public async Task DownloadLogo_ShouldBeAnAttachmentWithTheSafeHeaders()
    {
        _fakes.LogoDownload.Open.Returns(Svg);

        using var response = await Api.ActingAs(TestUser.Anonymous).GetAsync("api/downloads/demo-logo?token=live-token");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _fakes.LogoDownload.LastToken.ShouldBe("live-token");
        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/svg+xml");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("Cross-Origin-Resource-Policy").ShouldBe(["same-origin"]);
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldStartWith(SafeCsp);
        response.Headers.CacheControl!.ToString().ShouldBe("no-cache, private");
    }

    [Test]
    public async Task DownloadLogo_WhenTokenDead_ShouldBeNotFound()
    {
        _fakes.LogoDownload.Open.Throws(ApiException.NotFound("That download link is not valid."));

        using var response = await Api.ActingAs(TestUser.Anonymous).GetAsync("api/downloads/demo-logo?token=dead-token");

        var error = await ErrorOfAsync(response, HttpStatusCode.NotFound);
        error.Code.ShouldBe(ApiErrorCodes.NotFound);
        error.Field.ShouldBe(null);
    }

    [Test]
    public async Task Upload_WhenAccepted_ShouldMatchThePinnedShape()
    {
        var uploaded = new DemoUploadedDto("Sprint 22", null, null, Guid.Parse("00000000-0000-4000-8000-0000000000a1"), 50841, 3, "https://shiplean.example/p/SHIP/items/SHIP-9");
        _fakes.Uploads.Upload.Returns(uploaded);

        using var response = await SendFileAsync(HttpMethod.Post, "api/uploads/demo?token=live-token");

        var expected = new JsonObject
        {
            ["sprintName"] = "Sprint 22",
            ["videoAttachmentId"] = "00000000-0000-4000-8000-0000000000a1",
            ["videoBytes"] = 50841,
            ["chapters"] = 3,
            ["openUrl"] = "https://shiplean.example/p/SHIP/items/SHIP-9",
        };
        JsonNode.DeepEquals(await BodyOfAsync(response), expected).ShouldBeTrue();
        _fakes.Uploads.LastToken.ShouldBe("live-token");
    }

    [Test]
    public async Task Upload_WhenRefused_ShouldNameThePart()
    {
        _fakes.Uploads.Upload.Throws(ApiException.Validation("The video must be an MP4."));

        using var response = await SendFileAsync(HttpMethod.Post, "api/uploads/demo?token=live-token");

        var error = await ErrorOfAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Error.ShouldContain("video");
        error.Field.ShouldBeNull();
    }

    [Test]
    public async Task Upload_WhenTokenDead_ShouldBeNotFound()
    {
        _fakes.Uploads.Upload.Throws(ApiException.NotFound("That upload link is not valid."));

        using var response = await SendFileAsync(HttpMethod.Post, "api/uploads/demo?token=dead-token");

        var error = await ErrorOfAsync(response, HttpStatusCode.NotFound);
        error.Code.ShouldBe(ApiErrorCodes.NotFound);
        error.Field.ShouldBe(null);
    }

    private static readonly string FirstAsset = "00000a55-0000-4000-8000-000000000001";

    private static readonly byte[] Bytes = [10, 11, 12, 13, 14, 15];

    private static string Assets => $"api/projects/{Project}/demo-assets";

    private static DemoAssetsDto PinnedAssets() => Dto<DemoAssetsDto>(Pinned("demo-assets.json"));

    private static ApiException Refusal(string code, string field) => code switch
    {
        ApiErrorCodes.Validation => ApiException.Validation("Refused.", field),
        ApiErrorCodes.Conflict => ApiException.Conflict("Refused.", field),
        _ => ApiException.NotFound("That asset does not exist."),
    };

    private void ArrangeAsset(string contentType = "audio/mpeg", bool inline = false, string fileName = "ship-it-lean.mp3")
        => _fakes.AssetFiles.Add(Guid.Parse(Project), Guid.Parse(FirstAsset), Guid.Parse("00000a77-0000-4000-8000-000000000001"), fileName, contentType, Bytes, inline);

    [Test]
    public async Task AddAsset_ShouldAnswerThePinnedList()
    {
        var pinned = Pinned("demo-assets.json");
        _fakes.AssetForms.Add.Returns(true);
        _fakes.Assets.List.Returns(PinnedAssets());

        using var response = await SendFileAsync(HttpMethod.Post, Assets);

        JsonNode.DeepEquals(await BodyOfAsync(response), pinned).ShouldBeTrue();
    }

    [Test]
    public async Task EditAsset_ShouldAnswerThePinnedListForThatAsset()
    {
        var pinned = Pinned("demo-assets.json");
        _fakes.AssetForms.Edit.Returns(true);
        _fakes.Assets.List.Returns(PinnedAssets());

        using var response = await SendFileAsync(HttpMethod.Put, $"{Assets}/{FirstAsset}");

        JsonNode.DeepEquals(await BodyOfAsync(response), pinned).ShouldBeTrue();
        _fakes.AssetForms.EditedAsset.ShouldBe(Guid.Parse(FirstAsset));
    }

    [Test]
    public async Task RemoveAsset_ShouldAnswerThePinnedListAfterTheWrite()
    {
        var pinned = Pinned("demo-assets.json");
        _fakes.Assets.List.Returns(PinnedAssets());

        using var response = await Api.DeleteAsync($"{Assets}/{FirstAsset}");

        JsonNode.DeepEquals(await BodyOfAsync(response), pinned).ShouldBeTrue();
        _fakes.AssetWrites.Calls.Select(c => (c.Method, c.AssetId)).ShouldBe([("Remove", (Guid?)Guid.Parse(FirstAsset))]);
    }

    [Test]
    public async Task RestoreAsset_ShouldAnswerThePinnedListAfterTheWrite()
    {
        var pinned = Pinned("demo-assets.json");
        _fakes.Assets.List.Returns(PinnedAssets());

        using var response = await Api.PostJsonAsync($"{Assets}/{FirstAsset}/restore");

        JsonNode.DeepEquals(await BodyOfAsync(response), pinned).ShouldBeTrue();
        _fakes.AssetWrites.Calls.Select(c => (c.Method, c.AssetId)).ShouldBe([("Restore", (Guid?)Guid.Parse(FirstAsset))]);
    }

    [TestCase(ApiErrorCodes.Validation, HttpStatusCode.BadRequest, "file")]
    [TestCase(ApiErrorCodes.Validation, HttpStatusCode.BadRequest, "name")]
    [TestCase(ApiErrorCodes.Validation, HttpStatusCode.BadRequest, "kind")]
    [TestCase(ApiErrorCodes.Validation, HttpStatusCode.BadRequest, "whenToUse")]
    [TestCase(ApiErrorCodes.Validation, HttpStatusCode.BadRequest, "source")]
    [TestCase(ApiErrorCodes.Conflict, HttpStatusCode.Conflict, "name")]
    public async Task AddAsset_WhenRefused_ShouldAnswerItsStatusCodeAndField(string code, HttpStatusCode status, string field)
    {
        _fakes.AssetForms.Add.Throws(Refusal(code, field));

        using var response = await SendFileAsync(HttpMethod.Post, Assets);

        var error = await ErrorOfAsync(response, status);
        (error.Code, error.Field).ShouldBe((code, field));
    }

    [TestCase(ApiErrorCodes.Validation, HttpStatusCode.BadRequest, "file")]
    [TestCase(ApiErrorCodes.Conflict, HttpStatusCode.Conflict, "name")]
    [TestCase(ApiErrorCodes.NotFound, HttpStatusCode.NotFound, null)]
    public async Task EditAsset_WhenRefused_ShouldAnswerItsStatusCodeAndField(string code, HttpStatusCode status, string? field)
    {
        _fakes.AssetForms.Edit.Throws(Refusal(code, field ?? string.Empty));

        using var response = await SendFileAsync(HttpMethod.Put, $"{Assets}/{FirstAsset}");

        var error = await ErrorOfAsync(response, status);
        (error.Code, error.Field).ShouldBe((code, field));
    }

    [Test]
    public async Task RemoveAsset_WhenUnknown_ShouldBeNotFound()
    {
        _fakes.AssetWrites.Refusal = ApiException.NotFound("That asset does not exist.");

        using var response = await Api.DeleteAsync($"{Assets}/{FirstAsset}");

        var error = await ErrorOfAsync(response, HttpStatusCode.NotFound);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.NotFound, null));
    }

    [TestCase(ApiErrorCodes.Conflict, HttpStatusCode.Conflict, "name")]
    [TestCase(ApiErrorCodes.NotFound, HttpStatusCode.NotFound, null)]
    public async Task RestoreAsset_WhenRefused_ShouldAnswerItsStatusCodeAndField(string code, HttpStatusCode status, string? field)
    {
        _fakes.AssetWrites.Refusal = Refusal(code, field ?? string.Empty);

        using var response = await Api.PostJsonAsync($"{Assets}/{FirstAsset}/restore");

        var error = await ErrorOfAsync(response, status);
        (error.Code, error.Field).ShouldBe((code, field));
    }

    [Test]
    public async Task GetAssetContent_ShouldCarryTheSafeHeadersAndBeCachedOnlyForTheCurrentFile()
    {
        ArrangeAsset("image/svg+xml", inline: true, fileName: "logo.svg");

        using var current = await Api.GetAsync($"{Assets}/{FirstAsset}/content?v=00000a77000040008000000000000001");
        using var older = await Api.GetAsync($"{Assets}/{FirstAsset}/content?v=00000a77000040008000000000000000");

        current.StatusCode.ShouldBe(HttpStatusCode.OK);
        current.Content.Headers.ContentType!.MediaType.ShouldBe("image/svg+xml");
        current.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("inline");
        current.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        current.Headers.GetValues("Cross-Origin-Resource-Policy").ShouldBe(["same-origin"]);
        current.Headers.GetValues("Content-Security-Policy").Single().ShouldStartWith(SafeCsp);
        current.Headers.CacheControl!.ToString().ShouldBe("max-age=31536000, private, immutable");
        older.Headers.CacheControl!.ToString().ShouldBe("no-cache, private");
    }

    [Test]
    public async Task GetAssetContent_WhenAudio_ShouldAnswerARange()
    {
        ArrangeAsset();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Assets}/{FirstAsset}/content");
        request.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(1, 3);

        using var response = await Api.Http.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        response.Content.Headers.ContentRange!.ToString().ShouldBe("bytes 1-3/6");
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe([11, 12, 13]);
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldStartWith("sandbox");
    }

    [Test]
    public async Task GetAssetContent_WhenNoRangeIsAsked_ShouldBeWhole()
    {
        ArrangeAsset();

        using var response = await Api.GetAsync($"{Assets}/{FirstAsset}/content");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(Bytes);
    }

    [Test]
    public async Task GetAssetContent_WhenUnknown_ShouldBeNotFound()
    {
        using var response = await Api.GetAsync($"{Assets}/{FirstAsset}/content");

        var error = await ErrorOfAsync(response, HttpStatusCode.NotFound);
        (error.Code, error.Field).ShouldBe((ApiErrorCodes.NotFound, null));
    }

    [Test]
    public async Task DownloadAsset_ShouldBeAnAttachmentWithTheSafeHeadersAndAnswerARange()
    {
        _fakes.AssetTransfers.Download.Returns(() => new DemoAssetContent(Guid.Parse("00000a77-0000-4000-8000-000000000001"), "ship-it-lean.mp3", "audio/mpeg", new MemoryStream(Bytes), true));
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/downloads/demo-asset?token=live-token");
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(2, null);
        request.Headers.Add(TestAuthentication.UserHeader, TestAuthentication.AnonymousValue);

        using var response = await Api.Http.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        _fakes.AssetTransfers.LastToken.ShouldBe("live-token");
        response.Content.Headers.ContentRange!.ToString().ShouldBe("bytes 2-5/6");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("Cross-Origin-Resource-Policy").ShouldBe(["same-origin"]);
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldStartWith("sandbox");
        response.Headers.CacheControl!.ToString().ShouldBe("no-cache, private");
    }

    [Test]
    public async Task DownloadAsset_WhenAnSvg_ShouldKeepTheSvgPolicyAndDownloadItWhole()
    {
        _fakes.AssetTransfers.Download.Returns(() => new DemoAssetContent(Guid.NewGuid(), "logo.svg", "image/svg+xml", new MemoryStream(Bytes), false));

        using var response = await Api.ActingAs(TestUser.Anonymous).GetAsync("api/downloads/demo-asset?token=live-token");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldStartWith(SafeCsp);
    }

    [Test]
    public async Task DownloadAsset_WhenTokenDead_ShouldBeNotFound()
    {
        _fakes.AssetTransfers.Download.Throws(ApiException.NotFound("That download link is not valid."));

        using var response = await Api.ActingAs(TestUser.Anonymous).GetAsync("api/downloads/demo-asset?token=dead-token");

        var error = await ErrorOfAsync(response, HttpStatusCode.NotFound);
        (error.Code, error.Field, error.Error).ShouldBe((ApiErrorCodes.NotFound, null, "That download link is not valid."));
    }

    [Test]
    public async Task UploadAsset_WhenAccepted_ShouldAnswerTheUploadedShape()
    {
        _fakes.AssetTransfers.Upload.Returns(new DemoAssetUploadedDto("Cinematic Build", DemoAssetKind.Music, "bed.mp3", 4404019, true));
        using var request = new HttpRequestMessage(HttpMethod.Put, "api/uploads/demo-asset?token=live-token") { Content = new ByteArrayContent(Bytes) };
        request.Headers.Add(TestAuthentication.UserHeader, TestAuthentication.AnonymousValue);

        using var response = await Api.Http.SendAsync(request);

        var expected = new JsonObject { ["name"] = "Cinematic Build", ["kind"] = "music", ["fileName"] = "bed.mp3", ["sizeBytes"] = 4404019, ["replaced"] = true };
        JsonNode.DeepEquals(await BodyOfAsync(response), expected).ShouldBeTrue();
        _fakes.AssetTransfers.LastToken.ShouldBe("live-token");
    }

    [Test]
    public async Task UploadAsset_WhenTokenDead_ShouldBeNotFound()
    {
        _fakes.AssetTransfers.Upload.Throws(ApiException.NotFound("That upload link is not valid."));
        using var request = new HttpRequestMessage(HttpMethod.Put, "api/uploads/demo-asset?token=dead-token") { Content = new ByteArrayContent(Bytes) };
        request.Headers.Add(TestAuthentication.UserHeader, TestAuthentication.AnonymousValue);

        using var response = await Api.Http.SendAsync(request);

        var error = await ErrorOfAsync(response, HttpStatusCode.NotFound);
        (error.Code, error.Field, error.Error).ShouldBe((ApiErrorCodes.NotFound, null, "That upload link is not valid."));
    }

    private static IReadOnlyList<(HttpMethod Method, string Path)> AssetRoutes() =>
    [
        (HttpMethod.Post, Assets),
        (HttpMethod.Put, $"{Assets}/{FirstAsset}"),
        (HttpMethod.Delete, $"{Assets}/{FirstAsset}"),
        (HttpMethod.Post, $"{Assets}/{FirstAsset}/restore"),
    ];

    // The fakes have no reply set, so a call that reached the body would fail loudly: the refusal comes first.
    [Test]
    public async Task AssetWrites_WhenCallerIsOnlyAMember_ShouldBeForbiddenBeforeTheBody()
    {
        var answers = new List<(string Route, HttpStatusCode Status)>();
        foreach (var (method, path) in AssetRoutes())
        {
            using var response = await SendAsAsync(TestUser.Priya, method, path);
            answers.Add(($"{method} {path}", response.StatusCode));
        }

        answers.Where(a => a.Status != HttpStatusCode.Forbidden).ShouldBeEmpty();
        _fakes.AssetWrites.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task AssetRoutes_WhenCallerIsNoMember_ShouldBeNotFound()
    {
        var answers = new List<(string Route, HttpStatusCode Status)>();
        foreach (var (method, path) in AssetRoutes().Append((HttpMethod.Get, $"{Assets}/{FirstAsset}/content")))
        {
            using var response = await SendAsAsync(TestUser.Kai, method, path);
            answers.Add(($"{method} {path}", response.StatusCode));
        }

        answers.Where(a => a.Status != HttpStatusCode.NotFound).ShouldBeEmpty();
        _fakes.AssetWrites.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task GetAssetContent_WhenCallerIsAMember_ShouldBeServed()
    {
        ArrangeAsset();

        using var response = await SendAsAsync(TestUser.Priya, HttpMethod.Get, $"{Assets}/{FirstAsset}/content");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<HttpResponseMessage> SendAsAsync(TestUser user, HttpMethod method, string path)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        request.Headers.Add(TestAuthentication.UserHeader, user.Id?.ToString() ?? TestAuthentication.AnonymousValue);
        return await Api.Http.SendAsync(request);
    }
}
