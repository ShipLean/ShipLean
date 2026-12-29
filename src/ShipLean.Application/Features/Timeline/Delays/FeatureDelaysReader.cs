using ShipLean.Application.Features.Timeline.Build;
using ShipLean.Application.Features.Timeline.Facts;
using ShipLean.Contracts.Backlog;
using ShipLean.Contracts.Delays;

namespace ShipLean.Application.Features.Timeline.Delays;

// Each Feature's delays from its timeline facts as of now, in UTC with no viewer.
public sealed class FeatureDelaysReader(ITimelineFactsReader reader, ISprintFeatureReads backlog, TimeProvider clock) : IFeatureDelays
{
    public async Task<IReadOnlyList<FeatureDelays>> ForFeaturesAsync(Guid projectId, IReadOnlyList<Guid> featureIds, CancellationToken cancellationToken)
    {
        var asOf = clock.GetUtcNow();
        var delays = new List<FeatureDelays>(featureIds.Count);
        foreach (var featureId in featureIds)
        {
            var facts = await reader.ReadAsync(projectId, featureId, asOf, cancellationToken);
            delays.Add(FeatureDelayBuilder.Build(facts.Feature, TimelineBars.Execution(facts, asOf)));
        }

        return delays;
    }

    public async Task<IReadOnlyList<FeatureDelays>> ForSprintAsync(Guid projectId, Guid sprintId, CancellationToken cancellationToken)
    {
        var featureIds = (await backlog.FeaturesAsync(sprintId, cancellationToken)).Select(feature => feature.Id).ToArray();
        return await ForFeaturesAsync(projectId, featureIds, cancellationToken);
    }
}
