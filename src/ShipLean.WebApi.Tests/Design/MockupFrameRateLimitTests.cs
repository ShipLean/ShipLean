using System.Net;
using ShipLean.WebApi.Features.Design;

namespace ShipLean.WebApi.Tests.Design;

// Its own host: a spent per-IP budget would starve the other serving tests.
[TestFixture]
public class MockupFrameRateLimitTests : MockupFrameHost
{
    [Test]
    public async Task Serve_WhenRateLimited_ShouldStillCarryTheSandboxHeaders()
    {
        var baseUrl = await MintAsync();
        using var client = ShipLean.WebApi.Tests.Auth.AuthClient.Create(Host, sendClientHeader: false);
        for (var i = 0; i < MockupServices.RequestsPerMinutePerIp; i++)
        {
            using var allowed = await client.GetAsync(baseUrl + "dashboard.css");
            allowed.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var limited = await client.GetAsync(baseUrl + "dashboard.css");

        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        ShouldCarrySandboxHeaders(limited);
    }
}
