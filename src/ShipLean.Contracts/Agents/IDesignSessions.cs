namespace ShipLean.Contracts.Agents;

// The design agent session as DesignReview uses it. Implemented by AgentDispatch; DesignReview reaches it only through this interface.
public interface IDesignSessions
{
    // The design's live session, or null when it has none.
    Task<DesignSessionLive?> LiveAsync(Guid featureId, string designName, CancellationToken cancellationToken);

    // Hands a batch to the design's session. With no live session it starts one with startText as the guidance (Started = true); with a live one it queues a
    // prompted delivery whose body is promptText. A refused start (no connection, no repository) throws an ApiException with the start's message.
    Task<DesignSessionSent> SendAsync(Guid featureId, string designName, Guid senderId, string startText, string promptText, CancellationToken cancellationToken);

    // Stops the design's session the way Stop does; the next Send starts a fresh one.
    Task EndAsync(Guid featureId, string designName, Guid userId, CancellationToken cancellationToken);
}
