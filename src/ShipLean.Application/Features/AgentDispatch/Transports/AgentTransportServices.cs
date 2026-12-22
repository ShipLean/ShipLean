using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch.Transports;

public sealed class AgentTransportServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IAgentTransport, LinearWebhookTransport>();
        services.AddSingleton<IAgentTransport, CursorAgentTransport>();
        services.AddSingleton<AgentTransports>();
        services.AddSingleton<IAgentSessionEndHooks, AgentTransportEndHooks>();
        services.AddSingleton(sp => new Lazy<IAgentSessionEndHooks>(sp.GetRequiredService<IAgentSessionEndHooks>));
        services.AddSingleton<IAgentStartLimits, AgentStartLimits>();
    }
}
