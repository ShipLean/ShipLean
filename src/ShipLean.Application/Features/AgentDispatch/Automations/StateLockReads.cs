using System.Data.Common;
using ShipLean.Contracts.Automations;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// TODO: answers "nothing is held" until the reads over the automation_run table replace these empty answers.
public sealed class StateLockReads : IStateLockReads
{
    public Task<IReadOnlyDictionary<Guid, HeldState>> HeldAsync(IReadOnlyCollection<Guid> itemIds, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<Guid, HeldState>>(new Dictionary<Guid, HeldState>());

    public Task<IReadOnlyDictionary<Guid, StateLockDto>> ForItemsAsync(IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<Guid, StateLockDto>>(new Dictionary<Guid, StateLockDto>());

    public Task<IReadOnlyDictionary<Guid, AutomationSessionView>> ForSessionsAsync(IReadOnlyCollection<Guid> sessionIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyDictionary<Guid, AutomationSessionView>>(new Dictionary<Guid, AutomationSessionView>());

    public Task<string?> NoticeAsync(Guid itemId, CancellationToken cancellationToken = default)
        => Task.FromResult<string?>(null);
}
