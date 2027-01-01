namespace ShipLean.Contracts.Demos;

// What a Feature's demo covers (D19): the Feature, then every Feature under it that isn't Removed, at any depth, in backlog order.
public static class FeatureDemoCoverage
{
    public const int MaxFeatures = 40;

    // features holds the Feature itself and every Feature under it, Removed ones included: the walk goes through them.
    public static FeatureDemoCovered Of(Guid featureId, IReadOnlyList<FeatureDemoCandidate> features)
    {
        var children = features.Where(feature => feature.ParentId is not null)
            .OrderBy(feature => feature.BacklogOrder, StringComparer.Ordinal).ThenBy(feature => feature.Id)
            .ToLookup(feature => feature.ParentId!.Value);
        var all = new List<FeatureDemoCandidate>();
        Add(features.Single(feature => feature.Id == featureId), children, all);
        return new FeatureDemoCovered(
            [.. all.Take(MaxFeatures)],
            [.. all.Skip(MaxFeatures).Select(feature => new FeatureDemoOmittedFeature(feature.Key, feature.Title))]);
    }

    private static void Add(FeatureDemoCandidate feature, ILookup<Guid, FeatureDemoCandidate> children, List<FeatureDemoCandidate> all)
    {
        if (!feature.Removed)
        {
            all.Add(feature);
        }
        foreach (var child in children[feature.Id])
        {
            Add(child, children, all);
        }
    }
}
