using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;
using ShipLean.Contracts.Meetings;

namespace ShipLean.Application.Features.Meetings;

public sealed class MeetingServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IMeetingStore, MeetingStore>();
        services.AddSingleton<IMeetingsGate, MeetingsGate>();
        services.AddSingleton<IMeetingLinks, MeetingLinks>();
        services.AddSingleton<IAttendeeMatcher, AttendeeMatcher>();
        services.AddHostedService<ScribeWorksEnvStartup>();
    }
}
