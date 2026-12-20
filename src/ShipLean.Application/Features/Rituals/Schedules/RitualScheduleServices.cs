using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Schedules;

public sealed class RitualScheduleServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddSingleton<IRitualSchedules, RitualSchedules>();
}
