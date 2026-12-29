using System.Collections.Concurrent;
using ShipLean.Contracts.Automations;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// A settler double that records every call and ends nothing. OnSettle runs inside a call, to make it throw or to change a row mid pass.
internal sealed class RecordingAutomationSettler : IAutomationSettler
{
    private readonly ConcurrentQueue<Guid> _sessions = new();
    private readonly ConcurrentQueue<Guid> _runs = new();

    public IReadOnlyCollection<Guid> Sessions => _sessions;

    public IReadOnlyCollection<Guid> Runs => _runs;

    public Func<Guid, Task> OnSettle { get; set; } = _ => Task.CompletedTask;

    public void Clear()
    {
        _sessions.Clear();
        _runs.Clear();
        OnSettle = _ => Task.CompletedTask;
    }

    public Task SettleForSessionAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        _sessions.Enqueue(sessionId);
        return OnSettle(sessionId);
    }

    public Task SettleAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        _runs.Enqueue(runId);
        return OnSettle(runId);
    }
}
