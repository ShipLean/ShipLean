using System.Threading.RateLimiting;
using ShipLean.Contracts;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Findings.Collector;

// Each address gets a budget of requests, counted before a body is read. The rejection (429) is the sign-in module's
// global one. Behind the proxy the forwarded-headers middleware has already put the sender's address on the connection.
public sealed class FindingsCollectorServices : IServiceModule
{
    public const string RateLimit = "findings";
    public const int RequestsPerMinutePerIp = 120;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddRateLimiter(options => options.AddPolicy(RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
            ClientIpKey.For(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = RequestsPerMinutePerIp, Window = TimeSpan.FromMinutes(1) })));
}
