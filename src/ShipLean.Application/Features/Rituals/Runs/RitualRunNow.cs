using ShipLean.Contracts;
using ShipLean.Contracts.Rituals;

namespace ShipLean.Application.Features.Rituals.Runs;

// TODO: replaced by the Run now service, which claims the ritual's row, calls the run starter and answers the run it wrote.
public sealed class RitualRunNow(IProjectAccess access, IRitualsGate gate) : IRitualRunNow
{
    public async Task<RitualRunNowDto> RunAsync(Guid projectId, Guid ritualId, CancellationToken cancellationToken)
    {
        await access.RequireAsync(projectId, ProjectRole.Admin, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        return RitualPlaceholders.RunNow;
    }
}
