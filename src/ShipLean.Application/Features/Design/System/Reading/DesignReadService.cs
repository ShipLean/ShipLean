using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ShipLean.Application.Features.Design;

// The hosted loop around DesignReadWorker: every 30 seconds it reads the projects that are due (DesignRules.ReadEvery after their last look).
// It starts without the starter's execution context. The test host profile removes it.
public sealed class DesignReadService(DesignReadWorker worker, TimeProvider time, ILogger<DesignReadService> logger) : BackgroundService
{
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(30);

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        Task started;
        using (ExecutionContext.SuppressFlow())
        {
            started = base.StartAsync(cancellationToken);
        }

        return started;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Poll, time);
        try
        {
            do
            {
                await PassAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    // An exception out of a BackgroundService would stop the host, so a pass that blows up is logged and the next one runs.
    private async Task PassAsync(CancellationToken stoppingToken)
    {
        try
        {
            await worker.RunDueAsync(stoppingToken);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "A design read pass failed");
        }
    }
}
