using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Automations;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

public sealed class AutomationServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        // Scoped like IWorkItemStore, which calls it. The others are singletons: AgentSessionNotifier, which is one, reaches them.
        services.AddScoped<IStateLocks, StateLocks>();
        services.AddSingleton<IAutomationStarter, AutomationStarter>();
        services.AddSingleton<IAutomationSettler, AutomationSettler>();
        services.AddSingleton<IHeldCloses, HeldCloses>();
    }
}
