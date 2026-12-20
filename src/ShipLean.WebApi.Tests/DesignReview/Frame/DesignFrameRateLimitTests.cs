using System.Net;
using ShipLean.WebApi.Features.DesignReview;
using ShipLean.WebApi.Tests.Auth;

namespace ShipLean.WebApi.Tests.DesignReview.Frame;

// Its own host: a spent per-IP budget would starve the other serving tests.
[TestFixture]
public class DesignFrameRateLimitTests : DesignFrameHost
{
    [Test]
    public async Task Frame_WhenRateLimited_ShouldStillCarryTheReviewPolicy()
    {
        var baseUrl = await MintAsync();
        using var client = AuthClient.Create(Host, sendClientHeader: false);
        for (var i = 0; i < DesignFrameServices.RequestsPerMinutePerIp; i++)
        {
            using var allowed = await client.GetAsync(baseUrl + "review.css");
            (allowed.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound).ShouldBeTrue();
        }

        using var limited = await client.GetAsync(baseUrl + "review.css");

        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        ShouldCarryTheReviewPolicy(limited);
    }
}
