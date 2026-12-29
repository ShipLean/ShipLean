namespace ShipLean.Contracts.Delays;

// The big delays of Features (FeatureDelayRule says what counts). The caller checks access.
public interface IFeatureDelays
{
    // A Feature that never started has 0 hours and no delays.
    Task<IReadOnlyList<FeatureDelays>> ForFeaturesAsync(Guid projectId, IReadOnlyList<Guid> featureIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<FeatureDelays>> ForSprintAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken);
}
