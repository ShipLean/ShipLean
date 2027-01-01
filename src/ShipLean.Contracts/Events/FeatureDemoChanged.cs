namespace ShipLean.Contracts.Events;

// A Feature's demo changed (every demo write publishes this after commit): open Demo pages and sections refetch.
public sealed record FeatureDemoChanged(Guid ProjectId, Guid FeatureId) : ProjectEvent(ProjectId);
