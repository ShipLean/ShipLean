using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch;

public sealed class AgentUnreachableServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<AgentUnreachableSweeper>();
        services.AddHostedService<AgentUnreachableService>();
        services.AddSingleton<IAgentSessionActivity, AgentSessionActivity>();
        services.AddScoped<IAgentSessionRunLogs, RunLogs.AgentSessionRunLogs>();
    }
}
