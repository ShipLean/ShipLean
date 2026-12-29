using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.Videos;

public sealed class ItemVideoServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IItemVideos, ItemVideos>();
        services.AddScoped<IItemVideoUploads, ItemVideoUploads>();
        services.AddScoped<IPublishedVideos, PublishedVideos>();
        services.AddHostedService<ItemVideoYouTubePublisher>();
    }
}
