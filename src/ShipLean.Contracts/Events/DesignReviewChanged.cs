using ShipLean.Contracts.DesignReview;

namespace ShipLean.Contracts.Events;

// A design's review state changed (answers, comments, a batch, or a new version): an open review page refetches and decides whether to swap or wait.
// Version is the new version's number when Change is Version, otherwise null. DesignName is the attachment's name; it is never sent in a usage event.
public sealed record DesignReviewChanged(Guid ProjectId, Guid WorkItemId, string DesignName, DesignReviewChange Change, int? Version) : ProjectEvent(ProjectId);
