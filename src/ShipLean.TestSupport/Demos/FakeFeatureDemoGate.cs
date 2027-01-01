using System.Collections.Concurrent;
using ShipLean.Contracts.Demos;

namespace ShipLean.TestSupport.Demos;

// IFeatureDemoGate for tests of the callers: Ready is what IsReadyAsync answers, and Released lists each release.
public sealed class FakeFeatureDemoGate : IFeatureDemoGate
{
    private readonly ConcurrentQueue<(Guid ProjectId, Guid FeatureId)> _released = new();

    public bool Ready { get; set; }

    public IReadOnlyList<(Guid ProjectId, Guid FeatureId)> Released => [.. _released];

    public void Clear()
    {
        _released.Clear();
        Ready = false;
    }

    public Task<bool> IsReadyAsync(Guid featureId, CancellationToken cancellationToken = default) => Task.FromResult(Ready);

    public Task ReleaseAsync(Guid projectId, Guid featureId, CancellationToken cancellationToken = default)
    {
        _released.Enqueue((projectId, featureId));
        return Task.CompletedTask;
    }
}
