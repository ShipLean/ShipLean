using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts.Findings;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Features.Findings.Collector;

namespace ShipLean.WebApi.Tests.Findings.Collector;

// 120 requests a minute for one address. The test peer is loopback, so its X-Forwarded-For is believed; each test uses
// addresses of its own.
[TestFixture]
public class CollectorRateLimitTests : ApiFixture
{
    protected override TestUser SignedInAs => TestUser.Anonymous;

    protected override Action<IServiceCollection>? ConfigureTestServices
        => services => services.Replace(ServiceDescriptor.Singleton<IFindingsIntake>(new AnsweringIntake()));

    private async Task<IReadOnlyList<HttpStatusCode>> SendAMinutesWorthAsync(Func<int, HttpRequestMessage> request)
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < FindingsCollectorServices.RequestsPerMinutePerIp; i++)
        {
            statuses.Add(await CollectorRequests.StatusAsync(Client, request(i)));
        }

        return statuses;
    }

    [Test]
    public async Task Collector_WhenOneAddressSendsMoreThan120AMinute_ShouldAnswer429WithTheCorsHeader()
    {
        var allowed = await SendAMinutesWorthAsync(_ => CollectorRequests.Post(forwardedFor: "203.0.113.1"));

        // Not a batch: the limit answers before the body is read.
        using var oneMore = CollectorRequests.Post("not json", "203.0.113.1");
        using var limited = await Client.SendAsync(oneMore);
        var another = await CollectorRequests.StatusAsync(Client, CollectorRequests.Post(forwardedFor: "203.0.113.2"));

        FindingsCollectorServices.RequestsPerMinutePerIp.ShouldBe(120);
        allowed.ShouldAllBe(status => status == HttpStatusCode.NoContent);
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        CollectorRequests.AllowedOrigin(limited).ShouldBe("*");
        another.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Collector_WhenAnIpv6AddressChangesInsideItsBlock_ShouldCountItAsOne()
    {
        var allowed = await SendAMinutesWorthAsync(i => CollectorRequests.Post(forwardedFor: $"2001:db8:1::{i + 1:x}"));

        var sameBlock = await CollectorRequests.StatusAsync(Client, CollectorRequests.Post(forwardedFor: "2001:db8:1::ffff"));

        allowed.ShouldAllBe(status => status == HttpStatusCode.NoContent);
        sameBlock.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task Collector_WhenAnXFindingsClientIpHeaderIsSent_ShouldIgnoreIt()
    {
        var allowed = await SendAMinutesWorthAsync(i => Claiming($"198.51.100.{i + 1}"));

        var oneMore = await CollectorRequests.StatusAsync(Client, Claiming("198.51.100.200"));

        allowed.ShouldAllBe(status => status == HttpStatusCode.NoContent);
        oneMore.ShouldBe(HttpStatusCode.TooManyRequests);

        static HttpRequestMessage Claiming(string address)
        {
            var request = CollectorRequests.Post(forwardedFor: "203.0.113.3");
            request.Headers.Add("X-Findings-Client-IP", address);
            return request;
        }
    }
}
