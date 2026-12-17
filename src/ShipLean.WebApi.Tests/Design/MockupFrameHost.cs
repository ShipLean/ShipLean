using System.Net;
using Dapper;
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

namespace ShipLean.WebApi.Tests.Design;

// Shared by the mock-up serving tests: the seeded SHIP-104 files' bytes in an in-memory blob store (API hosts start with an empty one),
// a minted frame, and a cookie-less client like the sandboxed iframe's.
public abstract class MockupFrameHost : ApiFixture
{

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());

    protected static string FrameUrl(Guid projectId, string key = "SHIP-104") => $"api/projects/{projectId}/design/mockups/{key}/frame";

    protected async Task<string> MintAsync(TestUser? user = null)
    {
        using var response = await (user is null ? Api : Api.ActingAs(user)).PostJsonAsync(FrameUrl(SeedIds.Projects.Ship));
        return (await response.ReadAsync<MockupFrameDto>()).BaseUrl;
    }

    protected async Task<HttpResponseMessage> GetFileAsync(string baseUrl, string name, HttpClient? client = null)
    {
        using var anonymous = AuthClient.Create(Host, sendClientHeader: false);
        return await (client ?? anonymous).GetAsync(baseUrl + Uri.EscapeDataString(name));
    }

    protected async Task InsertFileAsync(Guid workItemId, string name, bool archived)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, archived_at) VALUES (gen_random_uuid(), @workItemId, @name, 'text/css', 10, 'ref', CASE WHEN @archived THEN now() END)",
            new { workItemId, name, archived });
    }

    protected static void ShouldCarrySandboxHeaders(HttpResponseMessage response)
    {
        response.Headers.GetValues("Content-Security-Policy").ShouldBe(["sandbox allow-scripts; frame-ancestors 'self'"]);
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
        response.Headers.Contains("X-Frame-Options").ShouldBeFalse();
    }

    protected static HttpStatusCode NotFound => HttpStatusCode.NotFound;
}
