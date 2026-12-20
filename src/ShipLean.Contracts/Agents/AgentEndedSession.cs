namespace ShipLean.Contracts.Agents;

// A session that reached a terminal or stale state, as an end hook and a transport's SessionEndedAsync see it. ExternalAgentId and
// ExternalRunId are what the transport recorded when it started the session (null for a webhook connection). State is the
// agent_session state it ended in (completed, failed, canceled or stale).
public sealed record AgentEndedSession(Guid SessionId, Guid ConnectionId, string? ExternalAgentId, string? ExternalRunId, string State);
