using Microsoft.Extensions.Logging;

namespace ShipLean.Application.Features.Design;

// Works the projects whose repository is due for a look, one after another. Tests drive RunDueAsync with their own clock;
// DesignReadService is the hosted loop. A project whose host is rate limiting waits (the reader sees the pause), so the rest
// of the pass costs no request to that host.
public sealed class DesignReadWorker(DesignSystemRows rows, DesignReader reader, TimeProvider clock, ILogger<DesignReadWorker> logger)
{
    public const int BatchSize = 10;

    // Answers how many projects it worked.
    public async Task<int> RunDueAsync(CancellationToken cancellationToken)
    {
        var worked = new HashSet<Guid>();
        while (true)
        {
            var claims = await rows.ClaimDueAsync(clock.GetUtcNow(), DesignReader.Lease, BatchSize, cancellationToken);
            var fresh = claims.Where(worked.Add).ToList();
            if (fresh.Count == 0)
            {
                break;
            }

            foreach (var projectId in fresh)
            {
                await WorkAsync(projectId, cancellationToken);
            }
        }

        return worked.Count;
    }

    // One project that fails does not stop the others.
    private async Task WorkAsync(Guid projectId, CancellationToken cancellationToken)
    {
        try
        {
            await reader.ReadClaimedAsync(projectId, cancellationToken);
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Reading the design system of project {ProjectId} failed", projectId);
        }
    }
}
