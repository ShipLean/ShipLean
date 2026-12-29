using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using ShipLean.Application.Features.AgentDispatch.Runs;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Blobs;

namespace ShipLean.Application.Features.AgentDispatch;

public sealed class AgentDispatchServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(sp => new Lazy<IBlobStore>(sp.GetRequiredService<IBlobStore>));
        services.AddSingleton<AgentSessionStarter>();
        services.AddSingleton<IAgentSessionStarter>(sp => sp.GetRequiredService<AgentSessionStarter>());
        services.AddSingleton<AgentTrigger>();
        services.AddSingleton<AgentPanelReader>();
        services.AddSingleton<AgentSessionEndpoints>();
        services.AddSingleton<AgentRuns>();
        services.AddHostedService<AgentDispatchSubscriber>();

        // Webhooks out. The client never follows a redirect (a 3xx is a failed delivery) and gives up after Linear's 5 s.
        services.AddHttpClient(AgentDeliverer.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        services.AddSingleton<AgentSessionNotifier>();
        services.AddSingleton(sp => new AgentDeliverer(
            sp.GetRequiredService<NpgsqlDataSource>(), sp.GetRequiredService<IAgentConnections>(), sp.GetRequiredService<AgentTransports>(), sp.GetRequiredService<AgentSessionNotifier>(),
            sp.GetRequiredService<IAgentDeliveryAttempts>(), sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<ILogger<AgentDeliverer>>()));
        services.AddHostedService<AgentDeliveryService>();
        services.AddSingleton<AgentPrompter>();
        services.AddSingleton<IAgentPrompts>(sp => sp.GetRequiredService<AgentPrompter>());
        services.AddSingleton<AgentStaleSweeper>();
        services.AddHostedService<AgentStaleService>();
        services.AddScoped<IAgentReports, AgentReports>();
    }
}
