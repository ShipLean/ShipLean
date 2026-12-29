using System.Data.Common;
using ShipLean.Contracts.Automations;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// TODO: keeps no close. The real one replaces it: it stores a merged pull request's close on the run that holds the item.
public sealed class HeldCloses : IHeldCloses
{
    public Task<bool> HoldAsync(Guid workItemId, string webhook, CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<Guid?> StillDueAsync(Guid workItemId, DbTransaction transaction, CancellationToken cancellationToken = default)
        => Task.FromResult<Guid?>(null);
}
