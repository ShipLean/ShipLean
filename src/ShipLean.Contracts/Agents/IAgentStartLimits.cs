namespace ShipLean.Contracts.Agents;

// A connection's own limit on live sessions, checked wherever a start is planned (the availability read, PlanAsync, StartAsync).
// Null when a session may start for the project on the connection, else AtCapacity. Implement and demo starts count; design sessions
// are never checked.
public interface IAgentStartLimits
{
    Task<AgentStartBlock?> CheckAsync(Guid projectId, AgentConnection connection, CancellationToken cancellationToken);
}
