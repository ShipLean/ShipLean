using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch.Transports;

// How a connection type gets a delivery to its agent. AgentDeliverer picks the transport whose Type is the connection's type.
// SessionEndedAsync is called once per end of one of its sessions (IAgentSessionEndHooks).
public interface IAgentTransport
{
    string Type { get; }

    Task<AgentSendResult> SendAsync(AgentDeliveryRow row, AgentConnection connection, CancellationToken cancellationToken);

    Task SessionEndedAsync(AgentEndedSession session, CancellationToken cancellationToken);
}
