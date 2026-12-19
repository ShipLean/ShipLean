using System.Net;
using System.Net.Http.Headers;
using Dapper;
using ShipLean.Contracts.Errors;
using System.Text;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.Auth;
using ShipLean.WebApi.Features.DesignReview;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.DesignReview.Frame;

// GET /api/design-frames/{token}/{name}: the seeded design and its sibling files, by plain name, with no cookie.
[TestFixture]
public class DesignFrameServeTests : DesignFrameHost
{
    private const string BridgeMarker = "review frame bridge";

    [Test]
    public async Task Frame_WhenServed_ShouldCarryTheReviewPolicyOnEveryResponse()
    {
        var baseUrl = await MintAsync();

        using var ok = await GetFileAsync(baseUrl, Design);
        using var missing = await GetFileAsync(baseUrl, "nothing.png");
        using var badToken = await GetFileAsync("/api/design-frames/not-a-token/", Design);

        (ok.StatusCode, missing.StatusCode, badToken.StatusCode).ShouldBe((HttpStatusCode.OK, NotFound, NotFound));
        ShouldCarryTheReviewPolicy(ok);
        ShouldCarryTheReviewPolicy(missing);
        ShouldCarryTheReviewPolicy(badToken);
    }

    [Test]
    public async Task Frame_WhenMockupServed_ShouldKeepItsOwnPolicy()
    {
        using var minted = await Api.PostJsonAsync($"api/projects/{SeedIds.Projects.Ship}/design/mockups/SHIP-104/frame");
        var mockupBase = (await minted.ReadAsync<ShipLean.Contracts.Design.MockupFrameDto>()).BaseUrl;

        using var response = await GetFileAsync(mockupBase, "dashboard.html");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.GetValues("Content-Security-Policy").ShouldBe(["sandbox allow-scripts; frame-ancestors 'self'"]);
    }

    [Test]
    public async Task Frame_WhenHtml_ShouldInjectOneScriptBeforeBody()
    {
        var baseUrl = await MintAsync();

        using var response = await GetFileAsync(baseUrl, Design);

        var html = await response.Content.ReadAsStringAsync();
        response.Content.Headers.ContentType!.ToString().ShouldBe("text/html; charset=utf-8");
        html.Split(BridgeMarker).Length.ShouldBe(2);
        html.IndexOf(BridgeMarker, StringComparison.Ordinal).ShouldBeLessThan(html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase));
        html.ShouldContain("data-lavish-question=\"D4\"");
    }

    [Test]
    public async Task Frame_WhenNotHtml_ShouldServeTheBytesAsUploaded()
    {
        var baseUrl = await MintAsync();

        using var served = await GetFileAsync(baseUrl, "dashboard-light.png");
        using var mockup = await Api.GetAsync($"api/attachments/{SeedIds.Design.ScreenLight}/content");

        served.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");
        (await served.Content.ReadAsByteArrayAsync()).ShouldBe(await mockup.Content.ReadAsByteArrayAsync());
    }

    [Test]
    public async Task Download_WhenDesignAttachment_ShouldServeTheUploadedBytesUnchanged()
    {
        var baseUrl = await MintAsync();
        using var framed = await GetFileAsync(baseUrl, Design);
        using var download = await Api.GetAsync($"api/attachments/{SeedIds.DesignReview.Page}/content");

        var uploaded = await download.Content.ReadAsStringAsync();
        var inFrame = await framed.Content.ReadAsStringAsync();

        uploaded.ShouldNotContain(BridgeMarker);
        inFrame.Replace(Encoding.ASCII.GetString(DesignReviewScript.Tag()), string.Empty, StringComparison.Ordinal).ShouldBe(uploaded);
    }

    [Test]
    public async Task Frame_WhenNotHtmlAndRangeRequested_ShouldAnswerPartialContent()
    {
        var baseUrl = await MintAsync();
        using var anonymous = AuthClient.Create(Host, sendClientHeader: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, baseUrl + "dashboard-light.png");
        request.Headers.Range = new RangeHeaderValue(0, 9);

        using var response = await anonymous.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        (await response.Content.ReadAsByteArrayAsync()).Length.ShouldBe(10);
        response.Content.Headers.ContentRange?.From.ShouldBe(0);
        response.Headers.AcceptRanges.ShouldContain("bytes");
    }

    [Test]
    public async Task Frame_WhenDesignReviewIsTurnedOffAfterTheTokenWasMinted_ShouldRefuseTheFile()
    {
        var baseUrl = await MintAsync();
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET design_review_enabled = false WHERE id = @id", new { id = SeedIds.Projects.Ship });
        try
        {
            using var response = await GetFileAsync(baseUrl, Design);

            (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignReviewDisabled);
        }
        finally
        {
            await connection.ExecuteAsync("UPDATE project SET design_review_enabled = true WHERE id = @id", new { id = SeedIds.Projects.Ship });
        }
    }
}
