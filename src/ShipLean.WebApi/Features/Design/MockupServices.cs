using System.Threading.RateLimiting;
using ShipLean.Contracts;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Design;

// GET /api/mockups/{token}/{name} is anonymous (the token is the credential), so each IP gets a budget. A page loads its sibling
// files in a burst, hence far more than the download route's. The rejection (429) is the sign-in module's global one.
public sealed class MockupServices : IServiceModule
{
    public const string RateLimit = "mockups";
    public const string Path = "/api/mockups";
    public const int RequestsPerMinutePerIp = 600;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddRateLimiter(options => options.AddPolicy(RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
            ClientIpKey.For(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = RequestsPerMinutePerIp, Window = TimeSpan.FromMinutes(1) })));
}
