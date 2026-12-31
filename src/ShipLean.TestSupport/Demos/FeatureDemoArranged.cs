namespace ShipLean.TestSupport.Demos;

// What FeatureDemoRows arranged: the Feature and, once a demo was asked for, the demo's hidden item (null before).
public sealed record FeatureDemoArranged(Guid ProjectId, Guid FeatureId, string FeatureKey, Guid? ItemId = null);
