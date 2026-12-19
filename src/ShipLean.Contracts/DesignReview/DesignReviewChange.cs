namespace ShipLean.Contracts.DesignReview;

// What a DesignReviewChanged event says moved: the answers, the comments, a batch, or the design's version.
public enum DesignReviewChange
{
    Answers,
    Comments,
    Batch,
    Version,
}
