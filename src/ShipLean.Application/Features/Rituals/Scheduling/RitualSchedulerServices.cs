using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;

namespace ShipLean.Application.Features.Rituals.Scheduling;

public sealed class RitualSchedulerServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<RitualScheduler>();
        services.AddHostedService<RitualSchedulerService>();
    }
}
