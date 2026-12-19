namespace ShipLean.Contracts.DesignReview;

// The project's design review setting. Callers check IProjectAccess first, so a non-member gets not_found and never design_review_disabled.
// Design review needs Design on too: turning Design off leaves design_review_enabled saved but inert.
public interface IDesignReviewGate
{
    // Throws ApiException with code design_review_disabled unless Design and design review are both on.
    Task RequireEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);

    Task<bool> IsEnabledAsync(Guid projectId, CancellationToken cancellationToken = default);
}
