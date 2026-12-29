using System.Data.Common;

namespace ShipLean.Contracts.Automations;

public interface IHeldCloses
{
    // Keeps a merged pull request's close on the run that holds the item. False: the item is not held, so close it now.
    Task<bool> HoldAsync(Guid workItemId, string webhook, CancellationToken cancellationToken = default);

    // The state to close the item to if the close rule still says so (nothing pending, one merged, item still open); else null.
    Task<Guid?> StillDueAsync(Guid workItemId, DbTransaction transaction, CancellationToken cancellationToken = default);
}
