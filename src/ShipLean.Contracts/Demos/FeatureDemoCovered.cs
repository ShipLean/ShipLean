namespace ShipLean.Contracts.Demos;

// The Features a demo gets a chapter for, in chapter order, and those over the limit, in the same order.
public sealed record FeatureDemoCovered(IReadOnlyList<FeatureDemoCandidate> Parts, IReadOnlyList<FeatureDemoOmittedFeature> Omitted);
