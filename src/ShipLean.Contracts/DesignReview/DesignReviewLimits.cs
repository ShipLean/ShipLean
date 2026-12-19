namespace ShipLean.Contracts.DesignReview;

// The longest text each design review field may hold. A frame message and a request cut or refuse anything longer.
public static class DesignReviewLimits
{
    public const int Selector = 1000;
    public const int Name = 200;
    public const int Quote = 500;
    public const int Snippet = 2000;
    public const int CommentBody = 10000;
    public const int BatchMessage = 10000;
    public const int BatchItems = 200;

    // A choice a design page sends: pinned to DESIGN_REVIEW_LIMITS in src/ShipLean.Core.Client/src/api/designReview.ts by design-limits.json.
    public const int ChoiceValue = 10000;
    public const int ChoiceLabel = 200;
    public const int ChoiceQuestion = 200;
}
