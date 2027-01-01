using System.Collections.Concurrent;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Errors;

namespace ShipLean.TestSupport.Demos;

// IFeatureDemoYouTubeRetry for tests of the callers: it records each Feature and answers Reply. Set Refusal and it throws that instead.
public sealed class FakeFeatureDemoYouTubeRetry : IFeatureDemoYouTubeRetry
{
    private readonly ConcurrentQueue<Guid> _calls = new();

    public IReadOnlyList<Guid> Calls => [.. _calls];

    public FeatureDemoDto? Reply { get; set; }

    public ApiException? Refusal { get; set; }

    public void Clear()
    {
        _calls.Clear();
        Reply = null;
        Refusal = null;
    }

    public Task<FeatureDemoDto> RetryAsync(Guid featureId, CancellationToken cancellationToken = default)
    {
        _calls.Enqueue(featureId);
        return Refusal is { } refusal ? throw refusal : Task.FromResult(Reply ?? throw new InvalidOperationException("The test set no reply."));
    }
}
