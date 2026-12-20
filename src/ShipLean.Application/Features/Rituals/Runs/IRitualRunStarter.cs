using System.Data.Common;

namespace ShipLean.Application.Features.Rituals.Runs;

public interface IRitualRunStarter
{
    // Runs on the caller's transaction, which holds the ritual's row lock. Applies the start rules and writes the run, and the session
    // when it may start. The caller commits, then calls PublishAsync.
    Task<RitualRunStarted> StartAsync(DbTransaction transaction, RitualRunRequest request, CancellationToken cancellationToken);

    // Writes one skipped run, `missed`, for times that passed while ShipLean was down. No start rules apply: it was down, whatever the last run was doing.
    Task<RitualRunStarted> RecordMissedAsync(DbTransaction transaction, RitualMissedRuns missed, CancellationToken cancellationToken);

    // Publishes RitualChanged and the ritual.run_started usage event, for every run.
    Task PublishAsync(RitualRunStarted started, CancellationToken cancellationToken);
}
