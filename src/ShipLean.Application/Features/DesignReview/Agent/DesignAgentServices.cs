using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Agent;

public sealed class DesignAgentServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IDesignAgentReads, DesignAgentReads>();
        services.AddScoped<IDesignAgentResults, DesignAgentResults>();
    }
}
