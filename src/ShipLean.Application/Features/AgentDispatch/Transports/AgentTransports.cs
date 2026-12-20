using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.AgentDispatch.Transports;

// The transport for a connection type. A type with no transport is a bug (a type was added to the CHECK without one), so it throws.
internal sealed class AgentTransports(IEnumerable<IAgentTransport> transports)
{
    // The last registration of a type wins, so a host can replace a transport.
    private readonly Dictionary<string, IAgentTransport> _byType = transports.GroupBy(t => t.Type).ToDictionary(g => g.Key, g => g.Last());

    public IAgentTransport For(string connectionType)
        => _byType.TryGetValue(connectionType, out var transport)
            ? transport
            : throw new InvalidOperationException($"No agent transport for connection type {connectionType}.");
}
