using System.Collections.Concurrent;
using ShipLean.Contracts.Agents;

namespace ShipLean.WebApi.Tests.AgentDispatch.Transports;

// An end hook double that records every call.
internal sealed class RecordingEndHooks : IAgentSessionEndHooks
{
    private readonly ConcurrentQueue<AgentEndedSession> _ended = new();

    public IReadOnlyCollection<AgentEndedSession> Ended => _ended;

    public Task SessionEndedAsync(AgentEndedSession session, CancellationToken cancellationToken)
    {
        _ended.Enqueue(session);
        return Task.CompletedTask;
    }
}
