using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;

namespace ShipLean.Application.Features.Findings.Retention;

public sealed class FindingsRetentionServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<FindingsRetentionSweeper>();
        services.AddHostedService<FindingsRetentionService>();
    }
}
