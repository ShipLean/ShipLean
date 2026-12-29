using ShipLean.Contracts.Delays;

namespace ShipLean.Application.Features.Timeline.Delays;

// TODO: replace the empty answers with delays built from each Feature's timeline and FeatureDelayRule.
public sealed class FeatureDelaysReader : IFeatureDelays
{
    public Task<IReadOnlyList<FeatureDelays>> ForFeaturesAsync(Guid projectId, IReadOnlyList<Guid> featureIds, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<FeatureDelays>>([.. featureIds.Select(id => new FeatureDelays(id, 0, 0, []))]);

    public Task<IReadOnlyList<FeatureDelays>> ForSprintAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<FeatureDelays>>([]);
}
