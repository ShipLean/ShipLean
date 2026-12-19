namespace ShipLean.Contracts.DesignReview;

// Body of POST api/work-items/{id}/design/batches. Items are the ids ticked; the server keeps only those still unsent or open. At most DesignReviewLimits.BatchItems.
public sealed record DesignBatchRequest(string DesignName, IReadOnlyList<Guid> Items, string? Message);
