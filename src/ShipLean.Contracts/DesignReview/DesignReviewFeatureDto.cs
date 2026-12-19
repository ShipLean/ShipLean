namespace ShipLean.Contracts.DesignReview;

// The Feature a design belongs to.
public sealed record DesignReviewFeatureDto(Guid Id, string Key, string Title);
