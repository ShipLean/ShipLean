using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch.Transports;

// The end hook: hands an ended session to its connection's transport.
internal sealed class AgentTransportEndHooks(IAgentConnections connections, AgentTransports transports) : IAgentSessionEndHooks
{
    public async Task SessionEndedAsync(AgentEndedSession session, CancellationToken cancellationToken)
    {
        if (await connections.GetAsync(session.ConnectionId, cancellationToken) is { } connection)
        {
            await transports.For(connection.Type).SessionEndedAsync(session, cancellationToken);
        }
    }
}
