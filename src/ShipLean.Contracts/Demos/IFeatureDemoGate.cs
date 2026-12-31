namespace ShipLean.Contracts.Demos;

// A Feature's demo waits for an analysis of that Feature saved since it finished.
public interface IFeatureDemoGate
{
    Task<bool> IsReadyAsync(Guid featureId, CancellationToken cancellationToken = default);

    // Starts a waiting demo, once. Never throws.
    Task ReleaseAsync(Guid projectId, Guid featureId, CancellationToken cancellationToken = default);
}
