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
        services.AddSingleton<DesignSystemRows>();
        services.AddSingleton<IDesignEngine, DesignEngine>();
        services.AddSingleton<DesignHostPause>();
        services.AddSingleton<DesignReader>();
        services.AddSingleton<IDesignReader>(sp => sp.GetRequiredService<DesignReader>());
        services.AddSingleton<DesignReadWorker>();
        services.AddHostedService<DesignReadService>();
        services.AddScoped<IDesignCheckStories, DesignCheckStories>();
        services.AddScoped<IDesignSystemReads, DesignSystemReads>();
    }
}
