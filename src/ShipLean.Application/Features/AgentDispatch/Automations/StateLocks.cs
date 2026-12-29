using System.Data.Common;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// TODO: locks nothing. The real lock replaces it: it refuses a held item, ends the open run and claims a new one.
public sealed class StateLocks : IStateLocks
{
    public Task<IReadOnlyList<ProjectEvent>> MoveAsync(StateMove move, DbTransaction transaction, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ProjectEvent>>([]);
}
