using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.DesignReview.Frame;

// The review frame route on SHIP, which has design review on: a member mints a token; anyone else gets not_found before the review gate is asked.
// reopen=true keeps the sweep's calls out of the opened count.
public sealed class DesignReviewFrameRows : IAccessSweepRows
{
    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("POST", "api/projects/{projectId:guid}/design/reviews/{itemKey}/frame", ProjectRole.Member,
            Url: $"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104/frame?name=review.html&reopen=true"),
    ];
}
