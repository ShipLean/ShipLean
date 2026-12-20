using System.Collections.Concurrent;
using ShipLean.Contracts.Agents;

namespace ShipLean.WebApi.Tests.AgentDispatch.Transports;

// An end hook double that records every call; FailNext makes the next call throw (after recording it).
internal sealed class RecordingEndHooks : IAgentSessionEndHooks
{
    private readonly ConcurrentQueue<AgentEndedSession> _ended = new();
    private Exception? _failNext;

    public IReadOnlyCollection<AgentEndedSession> Ended => _ended;

    public void FailNext(Exception failure) => Interlocked.Exchange(ref _failNext, failure);

    public Task SessionEndedAsync(AgentEndedSession session, CancellationToken cancellationToken)
    {
        _ended.Enqueue(session);
        return Interlocked.Exchange(ref _failNext, null) is { } failure ? Task.FromException(failure) : Task.CompletedTask;
    }
}
