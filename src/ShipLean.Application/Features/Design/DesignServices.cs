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
        // TODO: each placeholder is replaced by the engine, reader and story store of the tasks that follow.
        services.AddSingleton<IDesignEngine, PlaceholderDesignEngine>();
        services.AddSingleton<DesignHostPause>();
        services.AddSingleton<DesignReader>();
        services.AddSingleton<IDesignReader>(sp => sp.GetRequiredService<DesignReader>());
        services.AddSingleton<DesignReadWorker>();
        services.AddHostedService<DesignReadService>();
        services.AddScoped<IDesignCheckStories, PlaceholderDesignCheckStories>();
        services.AddScoped<IDesignSystemReads, DesignSystemReads>();
    }
}
