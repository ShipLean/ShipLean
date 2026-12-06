using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ShipLean.Application.Features.TaskChanges.Queue;

// The hosted loop around CommitQueueWorker. Everything it works from is in work_item_commit_queue, so a restart resumes where
// the last process stopped (a row it had claimed is free again when its lease runs out). It starts without the starter's
// execution context, as GitHubOutboxDeliveryService does.
public sealed class CommitQueueService(CommitQueueWorker worker, TimeProvider time, ILogger<CommitQueueService> logger) : BackgroundService
{
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(15);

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
            logger.LogError(failed, "A commit queue pass failed");
        }
    }
}
