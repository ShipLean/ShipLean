using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Demos;

// One story or bug the demo covers. FeatureKey is the Feature it is in: the demo's own, or one under it. Each Feature under the demo's
// own is listed too, just before its items, with its own key as FeatureKey: that is where a group's title comes from, whether or not
// the Feature has a chapter. Closed and Total on FeatureDemoDto count the stories and bugs only.
public sealed record FeatureDemoCoveredDto(string Key, string Title, WorkItemTypeId Type, StateRef State, string Url, string FeatureKey);
