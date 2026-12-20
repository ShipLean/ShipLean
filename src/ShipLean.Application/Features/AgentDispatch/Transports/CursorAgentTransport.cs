using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch.Transports;

// The cursor-cloud connection's transport.
// TODO: a skeleton that fails every send, replaced by the Cursor transport (create or follow up an agent through ICursorAgentsApi).
public sealed class CursorAgentTransport : IAgentTransport
{
    public string Type => AgentConnectionTypes.CursorCloud;

    public Task<AgentSendResult> SendAsync(AgentDeliveryRow row, AgentConnection connection, CancellationToken cancellationToken)
        => Task.FromResult<AgentSendResult>(new AgentSendResult.Failed(null, "The Cursor transport is not built yet."));

    public Task SessionEndedAsync(AgentEndedSession session, CancellationToken cancellationToken) => Task.CompletedTask;
}
