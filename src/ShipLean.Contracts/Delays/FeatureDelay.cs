namespace ShipLean.Contracts.Delays;

// All waits of one kind in one Feature, added up. ShareOfBuild is 0 to 1 with two decimals. Waits is longest first, at most 10; Hours counts them all.
public sealed record FeatureDelay(
    Guid FeatureId,
    string FeatureKey,
    string FeatureTitle,
    FeatureDelayKind Kind,
    double Hours,
    string Label,
    double ShareOfBuild,
    IReadOnlyList<FeatureDelayWait> Waits);
