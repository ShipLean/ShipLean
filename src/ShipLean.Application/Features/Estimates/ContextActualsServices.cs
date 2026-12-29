using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.Estimates;

public sealed class ContextActualsServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddScoped<IContextActuals, NoContextActuals>();
}
