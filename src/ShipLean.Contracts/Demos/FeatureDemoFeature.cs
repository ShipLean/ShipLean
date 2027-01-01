namespace ShipLean.Contracts.Demos;

// The Feature the demo is of. FinishedOn is the UTC day it last moved to a completed state.
public sealed record FeatureDemoFeature(string Key, string Title, string Url, DateOnly FinishedOn);
