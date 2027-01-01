namespace ShipLean.Contracts.Demos;

// A Feature that may be under the one being demoed. Removed means its state is in the Removed category.
public sealed record FeatureDemoCandidate(Guid Id, Guid? ParentId, string Key, string Title, string BacklogOrder, bool Removed);
