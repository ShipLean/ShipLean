using System.Data.Common;

namespace ShipLean.Contracts.Automations;

// Reads of the state locks that board automations hold.
public interface IStateLockReads
{
    // The items whose state is held now. transaction null: opens its own connection.
    Task<IReadOnlyDictionary<Guid, HeldState>> HeldAsync(IReadOnlyCollection<Guid> itemIds, DbTransaction? transaction = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, StateLockDto>> ForItemsAsync(IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken = default);

    // Finished runs, and the running ones with StateLocked set, by session id.
    Task<IReadOnlyDictionary<Guid, AutomationSessionView>> ForSessionsAsync(IReadOnlyCollection<Guid> sessionIds, CancellationToken cancellationToken = default);

    // One sentence for the Agent panel: why the item's last move started no agent, or that a stopping agent has not confirmed. Null when neither.
    Task<string?> NoticeAsync(Guid itemId, CancellationToken cancellationToken = default);
}
