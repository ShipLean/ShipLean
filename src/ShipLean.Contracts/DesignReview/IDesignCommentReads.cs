namespace ShipLean.Contracts.DesignReview;

// The Comments of the review page (DesignReviewDto). Implemented by the design comments lane in Application/Features/DesignReview.
public interface IDesignCommentReads
{
    // The design's comments with their replies, oldest first, across every version.
    Task<IReadOnlyList<DesignCommentDto>> CommentsAsync(Guid featureId, string designName, CancellationToken cancellationToken);
}
