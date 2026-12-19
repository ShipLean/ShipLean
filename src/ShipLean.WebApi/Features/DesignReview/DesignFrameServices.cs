using System.Threading.RateLimiting;
using ShipLean.Contracts;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.DesignReview;

// GET /api/design-frames/{token}/{name} is anonymous (the token is the credential), so each IP gets a budget of its own, as the mock-up route has. A design
// loads its sibling files in a burst. The rejection (429) is the sign-in module's global one.
public sealed class DesignFrameServices : IServiceModule
{
    public const string RateLimit = "designFrames";
    public const int RequestsPerMinutePerIp = 600;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddRateLimiter(options => options.AddPolicy(RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
            ClientIpKey.For(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = RequestsPerMinutePerIp, Window = TimeSpan.FromMinutes(1) })));
}
