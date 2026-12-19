namespace ShipLean.Contracts.DesignReview;

// The Agent of the review page (DesignReviewDto). Implemented by the design agent lane in Application/Features/DesignReview.
public interface IDesignAgentReads
{
    // The design's agent tab, or null when the project has no agent connection. A batch whose session is no longer live reads as Failed.
    Task<DesignAgentDto?> AgentAsync(Guid projectId, Guid featureId, string designName, CancellationToken cancellationToken);
}
