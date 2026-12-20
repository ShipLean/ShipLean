namespace ShipLean.Contracts.Agents;

// Moves a live session's last activity (the column the stale sweeper reads) to now, when its agent calls ShipLean with a session token.
// An ended session is left as it is.
public interface IAgentSessionActivity
{
    Task TouchAsync(Guid sessionId, CancellationToken cancellationToken = default);
}
