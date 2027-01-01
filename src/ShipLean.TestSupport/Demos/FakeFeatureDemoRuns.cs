using System.Collections.Concurrent;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;

namespace ShipLean.TestSupport.Demos;

// IFeatureDemoRuns for tests of the callers: it records each call and starts nothing. Set Refusal and every call throws it, after being recorded.
public sealed class FakeFeatureDemoRuns : IFeatureDemoRuns
{
    private readonly ConcurrentQueue<FeatureDemoRunCall> _calls = new();

    public IReadOnlyList<FeatureDemoRunCall> Calls => [.. _calls];

    public FeatureDemoDto? ButtonReply { get; set; }

    public FeatureDemoHandover? AgentReply { get; set; }

    public ApiException? Refusal { get; set; }

    public void Clear()
    {
        _calls.Clear();
        ButtonReply = null;
        AgentReply = null;
        Refusal = null;
    }

    public Task<FeatureDemoDto> CreateFromButtonAsync(Guid featureId, CancellationToken cancellationToken = default)
        => Record(new FeatureDemoRunCall(featureId), ButtonReply);

    public Task<FeatureDemoHandover> CreateForAgentAsync(Guid featureId, string baseUrl, string agentStamp, Guid? authorizationId, CancellationToken cancellationToken = default)
        => Record(new FeatureDemoRunCall(featureId, baseUrl, agentStamp, authorizationId), AgentReply);

    private Task<T> Record<T>(FeatureDemoRunCall call, T? reply)
        where T : class
    {
        _calls.Enqueue(call);
        return Refusal is { } refusal ? throw refusal : Task.FromResult(reply ?? throw new InvalidOperationException("The test set no reply."));
    }
}
