using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Hosting;
using Dapper;

namespace ShipLean.WebApi.Tests.Design;

// GET /api/mockups/{token}/{name}: the seeded SHIP-104 page and its sibling files, by plain name, with no cookie.
[TestFixture]
public class MockupFrameServeTests : MockupFrameHost
{
    private static readonly FakeTimeProvider Clock = new(TimeProvider.System.GetUtcNow());

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        base.ConfigureTestServices!(services);
        services.AddSingleton<TimeProvider>(Clock);
    };

    [Test]
    public async Task Serve_WhenHtmlByName_ShouldBeInlineHtmlWithSandboxAndSelfAncestors()
    {
        var baseUrl = await MintAsync();

        using var response = await GetFileAsync(baseUrl, "dashboard.html");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.ToString().ShouldBe("text/html; charset=utf-8");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("inline");
        (await response.Content.ReadAsStringAsync()).ShouldContain("mockup-seed-heading");
        ShouldCarrySandboxHeaders(response);
    }

    [Test]
    public async Task Serve_WhenSiblingCssByName_ShouldServeItUnmarked()
    {
        var baseUrl = await MintAsync();

        using var response = await GetFileAsync(baseUrl, "dashboard.css");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/css");
        ShouldCarrySandboxHeaders(response);
    }

    [Test]
    public async Task Serve_WhenPicture_ShouldKeepItsStoredType()
    {
        var baseUrl = await MintAsync();

        using var response = await GetFileAsync(baseUrl, "dashboard-light.png");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");
        response.Headers.CacheControl!.ToString().ShouldBe("max-age=300, private");
    }

    [Test]
    public async Task Serve_ShouldNotSendXFrameOptions()
    {
        var baseUrl = await MintAsync();

        using var response = await GetFileAsync(baseUrl, "dashboard.html");

        response.Headers.Contains("X-Frame-Options").ShouldBeFalse();
    }

    [Test]
    public async Task Serve_ShouldSendNoReferrer()
    {
        var baseUrl = await MintAsync();

        using var found = await GetFileAsync(baseUrl, "dashboard.html");
        using var missing = await GetFileAsync(baseUrl, "missing.css");

        found.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
        missing.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
    }

    [Test]
    public async Task Serve_WhenNameIsNotOnTheFeature_ShouldBeNotFoundWithTheSameHeaders()
    {
        var baseUrl = await MintAsync();

        using var response = await GetFileAsync(baseUrl, "nothing.png");

        response.StatusCode.ShouldBe(NotFound);
        ShouldCarrySandboxHeaders(response);
    }

    [Test]
    public async Task Serve_WhenFileIsOnAnotherItem_ShouldBeNotFoundWithTheSameHeaders()
    {
        await InsertFileAsync(SeedIds.WorkItems.Ship90, "other-item.css", archived: false);
        var baseUrl = await MintAsync();

        using var response = await GetFileAsync(baseUrl, "other-item.css");

        response.StatusCode.ShouldBe(NotFound);
        ShouldCarrySandboxHeaders(response);
    }

    [Test]
    public async Task Serve_WhenArchived_ShouldBeNotFound()
    {
        await InsertFileAsync(SeedIds.Design.Feature, "archived.css", archived: true);
        var baseUrl = await MintAsync();

        using var response = await GetFileAsync(baseUrl, "archived.css");

        response.StatusCode.ShouldBe(NotFound);
    }

    [Test]
    public async Task Serve_WhenTokenIsUnknown_ShouldBeNotFoundWithTheSameHeaders()
    {
        using var response = await GetFileAsync("/api/mockups/not-a-token/", "dashboard.html");

        response.StatusCode.ShouldBe(NotFound);
        ShouldCarrySandboxHeaders(response);
    }

    [Test]
    public async Task Serve_WhenPathHasMoreSegments_ShouldCarryTheSandboxHeadersToo()
    {
        var baseUrl = await MintAsync();
        using var client = ShipLean.WebApi.Tests.Auth.AuthClient.Create(Host, sendClientHeader: false);

        using var response = await client.GetAsync(baseUrl + "a/b");

        response.StatusCode.ShouldBe(NotFound);
        ShouldCarrySandboxHeaders(response);
    }

    [Test]
    public async Task Serve_WhenNameHasAnEscapedSlash_ShouldBeNotFoundWithTheSameHeaders()
    {
        var baseUrl = await MintAsync();

        using var response = await GetFileAsync(baseUrl, "a/b");

        response.StatusCode.ShouldBe(NotFound);
        ShouldCarrySandboxHeaders(response);
    }

    [Test]
    public async Task Serve_WhenTokenExpired_ShouldBeNotFound()
    {
        var baseUrl = await MintAsync();
        Clock.Advance(TimeSpan.FromMinutes(11));

        using var response = await GetFileAsync(baseUrl, "dashboard.html");

        response.StatusCode.ShouldBe(NotFound);
        ShouldCarrySandboxHeaders(response);
    }

    [Test]
    public async Task Serve_WhenUserLostAccess_ShouldBeNotFound()
    {
        var baseUrl = await MintAsync(TestUser.Priya);
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync(
                "UPDATE project_member SET archived_at = now() WHERE user_id = @user AND project_id = @project",
                new { user = SeedIds.Users.Priya, project = SeedIds.Projects.Ship });
        }

        using var response = await GetFileAsync(baseUrl, "dashboard.html");

        response.StatusCode.ShouldBe(NotFound);
        ShouldCarrySandboxHeaders(response);
    }

    [Test]
    public async Task AntiFraming_OtherPaths_ShouldStillDenyFraming()
    {
        using var response = await Api.GetAsync($"api/attachments/{SeedIds.Design.Page}/content");

        response.Headers.GetValues("X-Frame-Options").ShouldBe(["DENY"]);
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("frame-ancestors 'none'");
    }
}
