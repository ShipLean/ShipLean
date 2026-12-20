using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.AgentDispatch.Relay;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

public sealed class CursorApiServices : IServiceModule
{
    public const string HttpClientName = "cursor-api";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        // Cursor out. The handler reads HTTPS_PROXY and NO_PROXY like every .NET handler does, never follows a redirect, and gives up
        // after 30 s (a run's stream outlives that: the client reads it with ResponseHeadersRead and its own cancellation).
        services.AddHttpClient(HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = true });
        services.AddSingleton<ICursorAgentsApi, CursorAgentsHttpApi>();
        services.AddSingleton<ICursorRefusals, CursorRefusals>();
        services.AddSingleton<IAgentRelayLaunch, AgentRelayLaunch>();
    }
}
