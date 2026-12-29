using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Contracts;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.Estimates;

public sealed class TokenEstimatesServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddScoped<ITokenEstimates, TokenEstimates>();
}
