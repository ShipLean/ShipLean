using ShipLean.Application.Features.AgentDispatch.Cursor;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.TestSupport.Cursor;

// The in-process stand-in for Cursor's API: every call is recorded, and each method answers what the test scripted for it, or a canned answer
// in the contract's shape. Script a method with Script(nameof(ICursorAgentsApi.X), answers): the answers go out in order and the last one
// repeats. An answer that is an Exception is thrown; Refuse scripts a refusal, ScriptStream a run stream.
public sealed class FakeCursorApi(ICursorRefusals? refusals = null, TimeProvider? clock = null) : ICursorAgentsApi
{
    private readonly ICursorRefusals _refusals = refusals ?? new CursorRefusals();
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _gate = new();
    private readonly List<CursorApiCall> _calls = [];
    private readonly Dictionary<string, Queue<object>> _scripted = [];

    public IReadOnlyList<CursorApiCall> Calls
    {
        get
        {
            lock (_gate)
            {
                return [.. _calls];
            }
        }
    }

    public IReadOnlyList<CursorApiCall> CallsTo(string method) => [.. Calls.Where(c => c.Method == method)];

    public void Script(string method, params object[] answers)
    {
        lock (_gate)
        {
            _scripted[method] = new Queue<object>(answers);
        }
    }

    // A refusal as Cursor would send it: the kind comes from the real classifier, so the fake follows it when the classifier grows.
    public void Refuse(string method, int status, string body)
        => Script(method, new CursorApiException(status, body, _refusals.Classify(status, body)));

    // The answer of StreamRunAsync: the events in order, then (optionally) the failure, or the stream stays open until the caller cancels.
    public void ScriptStream(IReadOnlyList<CursorRunEvent> events, Exception? thenFail = null, bool thenStayOpen = false)
        => Script(nameof(StreamRunAsync), new ScriptedStream(events, thenFail, thenStayOpen));

    public Task<CursorSubToken> MintSubTokenAsync(CursorCall call, string email, CancellationToken ct = default)
        => Answer(nameof(MintSubTokenAsync), call, [email], () => new CursorSubToken(CursorWire.SubToken, _clock.GetUtcNow().AddHours(1)));

    public Task<CursorAgentCreated> CreateAgentAsync(CursorCall call, CursorAgentCreate create, CancellationToken ct = default)
        => Answer(nameof(CreateAgentAsync), call, [create], () => new CursorAgentCreated(create.AgentId, CursorWire.RunId, CursorWire.AgentUrl));

    public Task<CursorRunCreated> CreateRunAsync(CursorCall call, string agentId, CursorRunCreate create, CancellationToken ct = default)
        => Answer(nameof(CreateRunAsync), call, [agentId, create], () => new CursorRunCreated("run-2"));

    public Task CancelRunAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default)
        => Answer<object?>(nameof(CancelRunAsync), call, [agentId, runId], () => null);

    public Task ArchiveAsync(CursorCall call, string agentId, CancellationToken ct = default)
        => Answer<object?>(nameof(ArchiveAsync), call, [agentId], () => null);

    public Task UnarchiveAsync(CursorCall call, string agentId, CancellationToken ct = default)
        => Answer<object?>(nameof(UnarchiveAsync), call, [agentId], () => null);

    public async IAsyncEnumerable<CursorRunEvent> StreamRunAsync(
        CursorCall call, string agentId, string runId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var stream = await Answer(nameof(StreamRunAsync), call, [agentId, runId], () => new ScriptedStream([new CursorRunEvent("status", null, "FINISHED")], null, false));
        foreach (var runEvent in stream.Events)
        {
            ct.ThrowIfCancellationRequested();
            yield return runEvent;
        }

        if (stream.ThenFail is not null)
        {
            throw stream.ThenFail;
        }

        if (stream.ThenStayOpen)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        }
    }

    public Task<CursorRun> GetRunAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default)
        => Answer(nameof(GetRunAsync), call, [agentId, runId], () => new CursorRun("FINISHED", null));

    public Task<CursorUsage> GetUsageAsync(CursorCall call, string agentId, string runId, CancellationToken ct = default)
        => Answer(nameof(GetUsageAsync), call, [agentId, runId], () => new CursorUsage(1200, 340, 0.42m));

    public Task<IReadOnlyList<CursorModel>> ListModelsAsync(CursorCall call, CancellationToken ct = default)
        => Answer<IReadOnlyList<CursorModel>>(nameof(ListModelsAsync), call, [], () => [new CursorModel("composer-2", "Composer 2")]);

    private Task<T> Answer<T>(string method, CursorCall call, object[] arguments, Func<T> canned)
    {
        object? answer = null;
        lock (_gate)
        {
            _calls.Add(new CursorApiCall(method, call, arguments));
            if (_scripted.TryGetValue(method, out var queue))
            {
                answer = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
            }
        }

        return answer switch
        {
            null => Task.FromResult(canned()),
            Exception failure => Task.FromException<T>(failure),
            T value => Task.FromResult(value),
            _ => throw new InvalidOperationException($"{method} was scripted with a {answer.GetType().Name}, not a {typeof(T).Name}."),
        };
    }
}
