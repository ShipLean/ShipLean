using System.Net;
using Dapper;
using ShipLean.Contracts;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;

namespace ShipLean.WebApi.Tests.Demos.Assets;

// An asset's file is a row of attachment with a project and no work item. Every route of /api/attachments/{id} looks the file up through its work item,
// so it is 404 there, for a member and for an admin, and nothing is changed by trying. The same routes find an ordinary attachment.
[TestFixture]
public class DemoAssetRouteTests : ApiFixture
{
    private Guid _assetFile;
    private Guid _workItemFile;

    [OneTimeSetUp]
    public async Task ArrangeFilesAsync()
    {
        var blobs = Host.Services.GetRequiredService<IBlobStore>();
        await using var connection = await OpenDatabaseAsync();
        (_, _assetFile) = await new DemoAssetBuilder(SeedIds.Projects.Ship).WithName("Route check").WithFile("clip.mp4", "video/mp4", [1, 2, 3]).InsertAsync(connection, blobs);
        _workItemFile = Guid.NewGuid();
        using (var content = new MemoryStream([1, 2, 3]))
        {
            await blobs.PutAsync($"attachments/{_workItemFile}", content, "video/mp4", CancellationToken.None);
        }

        await connection.ExecuteAsync(
            "INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref) VALUES (@id, @item, 'clip.mp4', 'video/mp4', 3, @ref)",
            new { id = _workItemFile, item = SeedIds.WorkItems.Ship104, @ref = $"attachments/{_workItemFile}" });
    }

    private static IReadOnlyList<(HttpMethod Method, string Path)> Routes(Guid file) =>
    [
        (HttpMethod.Get, $"api/attachments/{file}/content"),
        (HttpMethod.Get, $"api/attachments/{file}/markdown"),
        (HttpMethod.Get, $"api/attachments/{file}/video"),
        (HttpMethod.Post, $"api/attachments/{file}/plays"),
        (HttpMethod.Post, $"api/attachments/{file}/screen-mockup"),
        (HttpMethod.Post, $"api/attachments/{file}/design"),
        (HttpMethod.Post, $"api/attachments/{file}/frame"),
        (HttpMethod.Post, $"api/attachments/{file}/youtube/retry"),
        (HttpMethod.Post, $"api/attachments/{file}/archive"),
    ];

    private async Task<HttpStatusCode> SendAsync(TestUser user, HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        if (method != HttpMethod.Get)
        {
            request.Content = new StringContent("{\"screenMockup\":true,\"design\":true}", System.Text.Encoding.UTF8, "application/json");
        }

        request.Headers.Add(ClientHeader.Name, ApiClient.ClientId);
        request.Headers.Add(TestAuthentication.UserHeader, user.Id?.ToString() ?? TestAuthentication.AnonymousValue);
        using var response = await Api.Http.SendAsync(request);
        return response.StatusCode;
    }

    [Test]
    public async Task EveryAttachmentRoute_WhenGivenAnAssetsFile_ShouldBeNotFoundForAnAdminAndAMember()
    {
        var statuses = new List<(string Route, HttpStatusCode Admin, HttpStatusCode Member)>();
        foreach (var (method, path) in Routes(_assetFile))
        {
            statuses.Add(($"{method} {path}", await SendAsync(TestUser.Joel, method, path), await SendAsync(TestUser.Priya, method, path)));
        }

        statuses.Where(s => s.Admin != HttpStatusCode.NotFound || s.Member != HttpStatusCode.NotFound).ShouldBeEmpty();
    }

    [Test]
    public async Task ContentRoute_WhenGivenAWorkItemsFile_ShouldFindIt()
    {
        var status = await SendAsync(TestUser.Joel, HttpMethod.Get, $"api/attachments/{_workItemFile}/content");

        status.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task ArchiveRoute_WhenGivenAnAssetsFile_ShouldLeaveItLive()
    {
        await SendAsync(TestUser.Joel, HttpMethod.Post, $"api/attachments/{_assetFile}/archive");

        await using var connection = await OpenDatabaseAsync();
        var archived = await connection.ExecuteScalarAsync<bool>("SELECT archived_at IS NOT NULL FROM attachment WHERE id = @id", new { id = _assetFile });
        archived.ShouldBeFalse();
    }

    [Test]
    public async Task ArchiveRoute_WhenGivenAWorkItemsFile_ShouldArchiveIt()
    {
        var file = await ArrangeWorkItemFileAsync();

        var status = await SendAsync(TestUser.Joel, HttpMethod.Post, $"api/attachments/{file}/archive");

        status.ShouldBe(HttpStatusCode.NoContent);
        await using var connection = await OpenDatabaseAsync();
        (await connection.ExecuteScalarAsync<bool>("SELECT archived_at IS NOT NULL FROM attachment WHERE id = @file", new { file })).ShouldBeTrue();
    }

    private async Task<Guid> ArrangeWorkItemFileAsync()
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref) VALUES (@id, @item, 'a.bin', 'application/octet-stream', 3, @ref)",
            new { id, item = SeedIds.WorkItems.Ship104, @ref = $"attachments/{id}" });
        return id;
    }
}
