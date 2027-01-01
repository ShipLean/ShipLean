using System.Threading.RateLimiting;
using ShipLean.Contracts;

namespace ShipLean.WebApi.Features.Findings.Collector;

public sealed class FindingsCollectorServices : IServiceModule
{
    public const string RateLimit = "findings";

    // TODO: no limit yet; replace with K2's requests a minute per address, partitioned by ClientIpKey.
    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddRateLimiter(options => options.AddPolicy(RateLimit, _ => RateLimitPartition.GetNoLimiter(RateLimit)));
}
