using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Runs;

// Run now: starts a run of the ritual for the admin who pressed it. Access, then role, then the gate. Throws conflict while a run is
// live, blocked when the run can't start and rate_limited within a minute of the last Run now.
public interface IRitualRunNow
{
    Task<RitualRunNowDto> RunAsync(Guid projectId, Guid ritualId, CancellationToken cancellationToken);
}
