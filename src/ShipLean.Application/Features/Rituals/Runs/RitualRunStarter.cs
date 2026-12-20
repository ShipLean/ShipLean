using System.Data.Common;

namespace ShipLean.Application.Features.Rituals.Runs;

// TODO: replaced by the scheduler's run starter, which applies the start rules and writes the run and its session.
public sealed class RitualRunStarter : IRitualRunStarter
{
    public Task<RitualRunStarted> StartAsync(DbTransaction transaction, RitualRunRequest request, CancellationToken cancellationToken)
        => throw new NotImplementedException("No route reaches the run starter yet.");

    public Task<RitualRunStarted> RecordMissedAsync(DbTransaction transaction, RitualMissedRuns missed, CancellationToken cancellationToken)
        => throw new NotImplementedException("No route reaches the run starter yet.");

    public Task PublishAsync(RitualRunStarted started, CancellationToken cancellationToken)
        => throw new NotImplementedException("No route reaches the run starter yet.");
}
