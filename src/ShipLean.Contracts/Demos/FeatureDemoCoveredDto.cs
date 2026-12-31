using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Demos;

// One story or bug the demo covers. FeatureKey is the Feature it is in: the demo's own, or one under it.
public sealed record FeatureDemoCoveredDto(string Key, string Title, WorkItemTypeId Type, StateRef State, string Url, string FeatureKey);
