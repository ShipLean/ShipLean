using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Admin;

public sealed class RitualAdminServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddScoped<IRitualAdmin, RitualAdmin>();
}
