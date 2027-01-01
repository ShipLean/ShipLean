using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Demos.Feature.Data;
using ShipLean.Application.Features.Demos.Feature.Prompt;
using ShipLean.Contracts;
using ShipLean.Contracts.Demos;

namespace ShipLean.Application.Features.Demos.Feature;

public sealed class FeatureDemoServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IFeatureDemoData, FeatureDemoDataReader>();
        services.AddScoped<IFeatureDemoPrompt, FeatureDemoPrompt>();
    }
}
