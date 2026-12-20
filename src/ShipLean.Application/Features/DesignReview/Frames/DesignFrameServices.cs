using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;

namespace ShipLean.Application.Features.DesignReview.Frames;

public sealed class DesignFrameServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<DesignFrames>();
        services.AddScoped<DesignFrameFiles>();
    }
}
