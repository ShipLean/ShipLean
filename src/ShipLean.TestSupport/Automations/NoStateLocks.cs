using System.Data.Common;
using ShipLean.Contracts.Automations;
using ShipLean.Contracts.Events;

namespace ShipLean.TestSupport.Automations;

// A lock that never holds anything, for tests that build the work item store by hand.
public sealed class NoStateLocks : IStateLocks
{
    public Task<IReadOnlyList<ProjectEvent>> MoveAsync(StateMove move, DbTransaction transaction, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ProjectEvent>>([]);
}
