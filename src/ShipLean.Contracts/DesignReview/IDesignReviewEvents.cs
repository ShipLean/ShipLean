namespace ShipLean.Contracts.DesignReview;

// Tells open review pages that a design's state moved (DesignReviewChanged). Every write of the review calls it after its commit; the new-version event
// of an upload is raised by the attachment store itself. Carries no free text: the design name only travels in the live event, never in a usage event.
public interface IDesignReviewEvents
{
    // version is the new version's number when change is Version, otherwise null.
    Task ChangedAsync(Guid projectId, Guid workItemId, string designName, DesignReviewChange change, int? version = null, CancellationToken cancellationToken = default);
}
