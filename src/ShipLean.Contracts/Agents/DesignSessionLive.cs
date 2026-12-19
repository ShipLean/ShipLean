namespace ShipLean.Contracts.Agents;

// A design's live agent session: its id and its state on the wire (as agent_session.state).
public sealed record DesignSessionLive(Guid SessionId, string State);
