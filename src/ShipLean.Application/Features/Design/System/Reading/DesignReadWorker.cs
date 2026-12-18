using Microsoft.Extensions.Logging;

namespace ShipLean.Application.Features.Design;

// Works the projects whose repository is due for a look, one after another. Tests drive RunDueAsync with their own clock;
// DesignReadService is the hosted loop. A project whose host is rate limiting waits (the reader sees the pause), so the rest
// of the pass costs no request to that host.
public sealed class DesignReadWorker(DesignSystemRows rows, DesignReader reader, TimeProvider clock, ILogger<DesignReadWorker> logger)
{
    // Answers how many projects it worked.
    public async Task<int> RunDueAsync(CancellationToken cancellationToken)
    {
        var worked = new HashSet<Guid>();
        while (true)
        {
            // One at a time: a lease runs from its claim, so claiming ahead would let the projects at the back of a batch lose theirs
            // while the ones before them are read.
            var claims = await rows.ClaimDueAsync(clock.GetUtcNow(), DesignReader.Lease, 1, cancellationToken);
            if (claims.Count == 0 || !worked.Add(claims[0]))
            {
                break;
            }

            await WorkAsync(claims[0], cancellationToken);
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
