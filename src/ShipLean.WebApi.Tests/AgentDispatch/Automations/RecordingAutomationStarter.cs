using System.Collections.Concurrent;
using System.Threading.Channels;
using ShipLean.Contracts.Automations;

namespace ShipLean.WebApi.Tests.AgentDispatch.Automations;

// A starter double that records every run it is asked to start and starts nothing. NextAsync waits for the next call by signal.
internal sealed class RecordingAutomationStarter : IAutomationStarter
{
    private readonly ConcurrentQueue<Guid> _runs = new();
    private readonly Channel<Guid> _calls = Channel.CreateUnbounded<Guid>();

    public IReadOnlyCollection<Guid> Runs => _runs;

    public void Clear()
    {
        _runs.Clear();
        while (_calls.Reader.TryRead(out _))
        {
            // Calls of an earlier test.
        }
    }

    public async Task<Guid> NextAsync()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        return await _calls.Reader.ReadAsync(limit.Token);
    }

    public Task StartAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        _runs.Enqueue(runId);
        _calls.Writer.TryWrite(runId);
        return Task.CompletedTask;
    }

    public Task StartForItemAsync(Guid workItemId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
