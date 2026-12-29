using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Delays;

namespace ShipLean.Application.Features.Delays;

public sealed class DelaysServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddScoped<IDelayQuestions, DelayQuestions>();
}
