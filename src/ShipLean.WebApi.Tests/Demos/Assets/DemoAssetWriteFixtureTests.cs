using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// What the asset write and serving tests share: a host over a blob store the test can read, and the page's form sent over HTTP. It has no tests of its own.
public abstract class DemoAssetWriteFixtureTests : ApiFixture
{
    protected static readonly Guid Project = SeedIds.Projects.Ship;

    protected InMemoryBlobStore Memory { get; } = new();

    // The store the host uses. A fixture that needs to hold a write at a point wraps Memory.
    protected virtual IBlobStore BlobStore => Memory;

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton(BlobStore);

    protected sealed record Part(string Name, string Value);

    protected sealed record FilePart(string FileName, string? ContentType, byte[] Bytes);

    protected static string AssetsPath(Guid? project = null, Guid? assetId = null, string? tail = null)
        => $"api/projects/{project ?? Project}/demo-assets" + (assetId is { } id ? $"/{id}" : string.Empty) + (tail is null ? string.Empty : $"/{tail}");

    protected static IReadOnlyList<Part> Fields(string name, string kind = "music", string? whenToUse = null, string? source = null)
        => [new("name", name), new("kind", kind), new("whenToUse", whenToUse ?? string.Empty), new("source", source ?? string.Empty)];

    protected static FilePart Mp3(params byte[] bytes) => new("track.mp3", "application/octet-stream", bytes.Length == 0 ? [1, 2, 3, 4, 5, 6, 7, 8] : bytes);

    // The fields first, then the file last, as the page sends them.
    protected static MultipartFormDataContent Form(IEnumerable<Part> fields, FilePart? file)
    {
        var form = new MultipartFormDataContent();
        foreach (var field in fields)
        {
            form.Add(new StringContent(field.Value), field.Name);
        }

        if (file is not null)
        {
            var content = new ByteArrayContent(file.Bytes);
            if (file.ContentType is not null)
            {
                content.Headers.ContentType = MediaTypeHeaderValue.Parse(file.ContentType);
            }

            if (file.FileName.Length == 0)
            {
                // What a browser sends for a file input left empty: a file part with no file name.
                content.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = "\"file\"", FileName = "\"\"" };
                form.Add(content);
            }
            else
            {
                form.Add(content, "file", file.FileName);
            }
        }

        return form;
    }

    protected Task<HttpResponseMessage> SendAsync(TestUser user, HttpMethod method, string path, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        request.Headers.Add(TestAuthentication.UserHeader, user.Id.ToString());
        return Api.Http.SendAsync(request);
    }

    protected Task<HttpResponseMessage> AddAsync(TestUser user, IEnumerable<Part> fields, FilePart? file, Guid? project = null)
        => SendAsync(user, HttpMethod.Post, AssetsPath(project), Form(fields, file));

    protected Task<HttpResponseMessage> EditAsync(TestUser user, Guid assetId, IEnumerable<Part> fields, FilePart? file, Guid? project = null)
        => SendAsync(user, HttpMethod.Put, AssetsPath(project, assetId), Form(fields, file));

    // Enums cross the wire as camelCase strings.
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerOptions.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    protected static async Task<DemoAssetsDto> ReadListAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<DemoAssetsDto>(Wire))!;
    }

    protected static Task<ApiError> RefusalOfAsync(HttpResponseMessage response, HttpStatusCode status) => ApiClient.ReadApiErrorAsync(response, status);

    // The settings answer: the one request the screen makes, holding the list.
    protected async Task<DemoAssetsDto> ListAsync(Guid? project = null)
    {
        using var response = await Api.GetAsync($"api/projects/{project ?? Project}/demo-settings");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<ProjectDemoSettingsAssets>(Wire))!.Assets;
    }

    private sealed record ProjectDemoSettingsAssets(DemoAssetsDto Assets);

    protected static Guid AssetIdOf(DemoAssetsDto list, string name) => list.Assets.Single(a => a.Name == name).Id;

    protected static string UniqueName(string stem) => $"{stem} {Guid.NewGuid():N}"[..Math.Min(stem.Length + 9, 120)];
}
