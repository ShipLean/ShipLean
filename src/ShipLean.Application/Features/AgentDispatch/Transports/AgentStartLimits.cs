using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch.Transports;

// TODO: never blocks; replaced by the capacity check that counts a project's live sessions on the connection against its cap.
internal sealed class AgentStartLimits : IAgentStartLimits
{
    public Task<AgentStartBlock?> CheckAsync(Guid projectId, AgentConnection connection, CancellationToken cancellationToken)
        => Task.FromResult<AgentStartBlock?>(null);
}
