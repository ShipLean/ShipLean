using ShipLean.Contracts;
using ShipLean.TestSupport;
using ShipLean.TestSupport.AccessSweep;

namespace ShipLean.WebApi.Tests.DesignReview.Routes;

// The design review routes except the frame's (DesignFrameRows) and the anonymous upload (RouteAllowList), on SHIP-104's seeded design: a member may call each, anyone else gets not_found
// before the gate is asked.
public sealed class DesignReviewSweepRows : IAccessSweepRows
{
    public const string DesignName = "review.html";

    private static readonly string Item = SeedIds.DesignReview.Feature.ToString();

    private static readonly string Anchor = """{"selector":"#opt-card","name":null,"textStart":null,"textEnd":null,"quote":"Team","snippet":"<div id=\"opt-card\"></div>"}""";

    public IEnumerable<AccessSweepRow> Rows =>
    [
        new("GET", "api/projects/{projectId:guid}/design/reviews/{itemKey}", ProjectRole.Member, Url: $"api/projects/{SeedIds.Projects.Ship}/design/reviews/SHIP-104?name={DesignName}"),
        new("POST", "api/work-items/{id:guid}/design/answers", ProjectRole.Member, Url: $"api/work-items/{Item}/design/answers",
            Body: $$"""{"designName":"{{DesignName}}","attachmentId":"{{SeedIds.DesignReview.Page}}","question":"D4","value":"recommended","label":"Option"}"""),
        new("POST", "api/work-items/{id:guid}/design/comments", ProjectRole.Member, Url: $"api/work-items/{Item}/design/comments",
            Body: $$"""{"designName":"{{DesignName}}","attachmentId":"{{SeedIds.DesignReview.Page}}","anchor":{{Anchor}},"body":"A comment"}"""),
        new("POST", "api/work-items/{id:guid}/design/comments/{commentId:guid}/replies", ProjectRole.Member, Url: $"api/work-items/{Item}/design/comments/{SeedIds.DesignReview.Comment}/replies", Body: """{"body":"A reply"}"""),
        new("POST", "api/work-items/{id:guid}/design/comments/{commentId:guid}/resolve", ProjectRole.Member, Url: $"api/work-items/{Item}/design/comments/{SeedIds.DesignReview.Comment}/resolve"),
        new("POST", "api/work-items/{id:guid}/design/comments/{commentId:guid}/reopen", ProjectRole.Member, Url: $"api/work-items/{Item}/design/comments/{SeedIds.DesignReview.Comment}/reopen"),
        new("POST", "api/work-items/{id:guid}/design/batches", ProjectRole.Member, Url: $"api/work-items/{Item}/design/batches",
            Body: $$"""{"designName":"{{DesignName}}","items":["{{SeedIds.DesignReview.Comment}}"],"message":"Please look"}"""),
        new("POST", "api/work-items/{id:guid}/design/session/end", ProjectRole.Member, Url: $"api/work-items/{Item}/design/session/end", Body: $$"""{"designName":"{{DesignName}}"}"""),
        new("POST", "api/attachments/{id:guid}/design", ProjectRole.Member, Url: $"api/attachments/{SeedIds.DesignReview.Page}/design", Body: """{"design":true}"""),
    ];
}
