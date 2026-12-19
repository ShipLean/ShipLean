using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Design;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Auth;
using ShipLean.WebApi.Tests.Sprints.Api;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.LocalEnvironment.Blobs;

namespace ShipLean.WebApi.Tests.DesignReview.Frame;

// Shared by the review frame tests: the seeded attachment bytes in an in-memory blob store (API hosts start with an empty one), a minted review frame
// for SHIP-104's design, and a cookie-less client like the sandboxed iframe's.
public abstract class DesignFrameHost : ApiFixture
{
    public const string Design = "review.html";

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());

    protected static string FrameUrl(Guid projectId, string name = Design, bool reopen = false, string key = "SHIP-104")
        => $"api/projects/{projectId}/design/reviews/{key}/frame?name={Uri.EscapeDataString(name)}&reopen={(reopen ? "true" : "false")}";

    protected async Task<string> MintAsync(bool reopen = false)
    {
        using var response = await Api.PostJsonAsync(FrameUrl(SeedIds.Projects.Ship, reopen: reopen));
        return (await response.ReadAsync<MockupFrameDto>()).BaseUrl;
    }

    protected async Task<HttpResponseMessage> GetFileAsync(string baseUrl, string name)
    {
        using var anonymous = AuthClient.Create(Host, sendClientHeader: false);
        return await anonymous.GetAsync(baseUrl + Uri.EscapeDataString(name));
    }

    protected static void ShouldCarryTheReviewPolicy(HttpResponseMessage response)
    {
        response.Headers.GetValues("Content-Security-Policy").ShouldBe(["sandbox allow-scripts allow-forms; form-action 'none'; frame-ancestors 'self'"]);
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
        response.Headers.Contains("X-Frame-Options").ShouldBeFalse();
    }

    protected static HttpStatusCode NotFound => HttpStatusCode.NotFound;
}
