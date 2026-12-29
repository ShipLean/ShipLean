using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Automations;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

public sealed class AutomationSweepServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        // AgentSessionNotifier takes the settler lazily.
        services.AddSingleton(sp => new Lazy<IAutomationSettler>(sp.GetRequiredService<IAutomationSettler>));
        services.AddSingleton<AutomationSweeper>();
        services.AddHostedService<AutomationSweepService>();
    }
}
