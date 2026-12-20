using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ShipLean.Application.Features.Rituals.Scheduling;

// Every node runs RitualScheduler every 15 seconds (decision D9). The wait is a Task.Delay on the time provider that starts before the
// pass, so a pass that takes long doesn't stretch the period and a fake clock doesn't replay the periods it skipped. A pass that fails is
// logged and tried again after the wait. Test and local hosts remove it (HostProfiles), so nothing starts runs by itself there.
public sealed class RitualSchedulerService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<RitualSchedulerService> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(15);

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        Task started;
        // Like the other loops: run without the starter's execution context.
        using (ExecutionContext.SuppressFlow())
        {
            started = base.StartAsync(cancellationToken);
        }
        return started;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var wait = Task.Delay(Every, clock, stoppingToken);
                await PassAsync(stoppingToken);
                await wait;
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    private async Task PassAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<RitualScheduler>().TickAsync(stoppingToken);
        }
        // A cancellation that doesn't come from the host stopping (a timeout inside the pass) is a failed pass like any other.
        catch (Exception failed) when (failed is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            logger.LogError(failed, "The ritual scheduler pass failed; it tries again in {Seconds} seconds", Every.TotalSeconds);
        }
    }
}
