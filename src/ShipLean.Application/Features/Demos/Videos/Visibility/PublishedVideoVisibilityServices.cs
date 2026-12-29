using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.Videos.Visibility;

public sealed class PublishedVideoVisibilityServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
        => services.AddScoped<IPublishedVideoVisibility, PublishedVideoVisibility>();
}
