namespace ShipLean.Contracts.Agents;

// What IDesignSessions.SendAsync did: the session that took the batch, and whether this send started it.
public sealed record DesignSessionSent(Guid SessionId, bool Started);
