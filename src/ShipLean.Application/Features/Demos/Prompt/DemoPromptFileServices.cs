using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;

namespace ShipLean.Application.Features.Demos.Prompt;

public sealed class DemoPromptFileServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(provider => DemoPromptFileSettings.FromConfiguration(provider.GetRequiredService<IConfiguration>()));
        services.AddHostedService<DemoPromptFileSettingsStartup>();
    }
}
