using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;

namespace ShipLean.Application.Features.Design;

public sealed class DesignServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IDesignGate, DesignGate>();
        services.AddSingleton<IDesignMockupReads, DesignMockupReads>();
    }
}
