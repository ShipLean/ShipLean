namespace ShipLean.Contracts.Agents;

// Reads a ritual's session as the panel draws it.
public interface IRitualSessionReads
{
    Task<AgentSessionDto?> ReadAsync(Guid sessionId, ProjectRole viewerRole, CancellationToken cancellationToken);
}
