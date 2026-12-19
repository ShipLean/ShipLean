namespace ShipLean.Contracts.DesignReview;

// The review page's one read (DesignReviewDto), for the design_review MCP tool: access first, then the design review gate, then the page.
public interface IDesignReviewPage
{
    Task<DesignReviewDto> GetAsync(Guid projectId, string itemKey, string? name, CancellationToken cancellationToken);
}
