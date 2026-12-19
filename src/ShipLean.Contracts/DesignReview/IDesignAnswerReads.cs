namespace ShipLean.Contracts.DesignReview;

// The Asks and Answers of the review page (DesignReviewDto). Implemented by the design answers lane in Application/Features/DesignReview.
// DesignReview composes the page from this and its two siblings and never reaches another feature directly.
public interface IDesignAnswerReads
{
    // The decisions and questions on the Feature that the design's current version names (data-lavish-question="D<n>" or "Q<n>"), in page order.
    Task<IReadOnlyList<DesignAskDto>> AsksAsync(Guid featureId, string designName, CancellationToken cancellationToken);

    // The answers confirmed for the design, oldest first.
    Task<IReadOnlyList<DesignAnswerDto>> AnswersAsync(Guid featureId, string designName, CancellationToken cancellationToken);
}
