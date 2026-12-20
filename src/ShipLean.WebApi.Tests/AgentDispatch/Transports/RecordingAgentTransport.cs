using System.Collections.Concurrent;
using ShipLean.Application.Features.AgentDispatch;
using ShipLean.Application.Features.AgentDispatch.Transports;
using ShipLean.Contracts.Agents;

namespace ShipLean.WebApi.Tests.AgentDispatch.Transports;

// A transport double for one connection type: answers every send with the given result and records what it was asked.
internal sealed class RecordingAgentTransport(string type, AgentSendResult result) : IAgentTransport
{
    private readonly ConcurrentQueue<AgentDeliveryRow> _sent = new();

    public string Type => type;

    public IReadOnlyCollection<AgentDeliveryRow> Sent => _sent;

    public Task<AgentSendResult> SendAsync(AgentDeliveryRow row, AgentConnection connection, CancellationToken cancellationToken)
    {
        _sent.Enqueue(row);
        return Task.FromResult(result);
    }

    public Task SessionEndedAsync(AgentEndedSession session, CancellationToken cancellationToken) => Task.CompletedTask;
}
