using System.Globalization;
using ShipLean.Contracts.Agents.Cursor;

namespace ShipLean.TestSupport.Cursor;

// The in-process stand-in for Cursor's API: every call is recorded, and each method answers what the test scripted for it, or a canned answer
// in the contract's shape. Script a method with Script(nameof(ICursorAgentsApi.X), answers): the answers go out in order and the last one
// repeats. An answer that is an Exception is thrown (a CursorApiException for a refusal). A stream's answer is an IReadOnlyList of CursorRunEvent.
public sealed class FakeCursorApi : ICursorAgentsApi
{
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

    public Task<CursorSubToken> MintSubTokenAsync(CursorCall call, string email, CancellationToken ct = default)
        => Answer(nameof(MintSubTokenAsync), call, [email], () => new CursorSubToken(CursorWire.SubToken, DateTimeOffset.Parse(CursorWire.SubTokenExpiresAt, CultureInfo.InvariantCulture)));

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
        var events = await Answer<IReadOnlyList<CursorRunEvent>>(
            nameof(StreamRunAsync), call, [agentId, runId], () => [new CursorRunEvent("status", null, "FINISHED")]);
        foreach (var runEvent in events)
        {
            ct.ThrowIfCancellationRequested();
            yield return runEvent;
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

// One call the fake saw: the method name (nameof(ICursorAgentsApi.X)), the CursorCall and the other arguments in order.
public sealed record CursorApiCall(string Method, CursorCall Call, IReadOnlyList<object> Arguments);
