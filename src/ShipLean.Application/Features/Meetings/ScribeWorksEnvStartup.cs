using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace ShipLean.Application.Features.Meetings;

// Reads SHIPLEAN_SCRIBEWORKS_URL once at host start, so a value that is not an address fails startup naming the setting.
public sealed class ScribeWorksEnvStartup(IConfiguration configuration) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        ScribeWorksEnv.Read(configuration);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
