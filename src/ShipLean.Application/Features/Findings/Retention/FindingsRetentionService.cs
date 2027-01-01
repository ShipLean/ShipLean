using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ShipLean.Application.Features.Findings.Retention;

// The hosted loop around FindingsRetentionSweeper: a pass at the start, then every 24 hours. The wait is a Task.Delay on the time
// provider that starts before the pass, so a fake clock doesn't replay the days it skipped. A pass that fails is logged and tried
// again after the wait, rather than allowed to stop the host.
public sealed class FindingsRetentionService(FindingsRetentionSweeper sweeper, TimeProvider clock, ILogger<FindingsRetentionService> logger) : BackgroundService
{
    private const int ChunkSize = 10_000;

    private static readonly TimeSpan Every = TimeSpan.FromHours(24);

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
            var deleted = await sweeper.SweepAsync(ChunkSize, stoppingToken);
            logger.LogInformation("Deleted {Count} findings older than 13 months", deleted);
        }
        // A cancellation that doesn't come from the host stopping (a timeout inside the pass) is a failed pass like any other.
        catch (Exception failed) when (failed is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            logger.LogError(failed, "Deleting old findings failed; it is tried again in a day");
        }
    }
}
