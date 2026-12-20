using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;

namespace ShipLean.Application.Features.AgentDispatch.Cursor;

public sealed class CursorWatchServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<CursorUsageWriter>();
        services.AddSingleton<CursorRunWatcher>();
        services.AddHostedService(sp => sp.GetRequiredService<CursorRunWatcher>());
    }
}
