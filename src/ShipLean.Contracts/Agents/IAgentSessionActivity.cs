namespace ShipLean.Contracts.Agents;

// Moves a live session's last activity (the column the stale sweeper reads) to now, when its agent calls ShipLean with a session token.
// An ended session is left as it is.
public interface IAgentSessionActivity
{
    Task TouchAsync(Guid sessionId, CancellationToken cancellationToken = default);

    // Whether the person who started a session may still act: not disabled, and still a live member of the session's project. A session token
    // stops working for anyone who fails this, the same as a cookie or an OAuth agent token ends when its user is disabled.
    Task<bool> CreatorMayActAsync(Guid creatorId, Guid projectId, CancellationToken cancellationToken = default);
}
