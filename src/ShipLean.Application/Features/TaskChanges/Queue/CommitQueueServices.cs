using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts;

namespace ShipLean.Application.Features.TaskChanges.Queue;

// The commit queue (SHIP-2460): its rows, the per-host pause, the worker and its hosted loop. The test host profile removes the
// loop; tests drive CommitQueueWorker.RunDueAsync themselves.
public sealed class CommitQueueServices : IServiceModule
{
    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<CodeHostPause>();
        services.AddSingleton<CommitQueueRows>();
        services.AddSingleton<CommitQueueWorker>();
        services.AddHostedService<CommitQueueService>();
    }
}
