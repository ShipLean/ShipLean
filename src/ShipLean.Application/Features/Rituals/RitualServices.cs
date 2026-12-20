using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals;

public sealed class RitualServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IRitualsGate, RitualsGate>();
    }
}
