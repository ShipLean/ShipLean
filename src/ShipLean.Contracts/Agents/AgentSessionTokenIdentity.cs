namespace ShipLean.Contracts.Agents;

// Who a session token stands for: the live session, its item and project, the person who started it, and the connection it runs on.
public sealed record AgentSessionTokenIdentity(Guid SessionId, Guid WorkItemId, Guid ProjectId, Guid CreatorId, string ConnectionName);
