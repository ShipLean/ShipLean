using System.Data.Common;
using ShipLean.Contracts.Events;

namespace ShipLean.Contracts.Automations;

public interface IStateLocks
{
    // Called once by the store for a write that changes an existing item's state, in its transaction, after the row lock and the
    // rules. Held by another run: throws ApiException.StateLocked. Else ends the open run (own: moved, or closed for a Webhook
    // write; leftover: overtaken) and writes next_state_id = ToStateId on an own run, then claims a new run when an automation
    // matches and may start. Returns the events to publish after commit.
    Task<IReadOnlyList<ProjectEvent>> MoveAsync(StateMove move, DbTransaction transaction, CancellationToken cancellationToken = default);
}
