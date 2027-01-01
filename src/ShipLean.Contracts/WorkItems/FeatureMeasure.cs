namespace ShipLean.Contracts.WorkItems;

// How a Feature is measured: what is counted, where it stands today, the target, by when, and where the number comes from.
// Result is null until someone has looked. FeatureFieldRules.CheckMeasure holds the rules.
public sealed record FeatureMeasure(string What, string Today, string Target, string By, string Source, FeatureMeasureResult? Result);
