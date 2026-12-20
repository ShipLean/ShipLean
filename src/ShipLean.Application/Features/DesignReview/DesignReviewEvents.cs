using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Events;

namespace ShipLean.Application.Features.DesignReview;

// IDesignReviewEvents over the project's live event stream.
public sealed class DesignReviewEvents(IProjectEvents events) : IDesignReviewEvents
{
    public Task ChangedAsync(Guid projectId, Guid workItemId, string designName, DesignReviewChange change, int? version = null, CancellationToken cancellationToken = default)
        => events.PublishAsync(new DesignReviewChanged(projectId, workItemId, designName, change, version));
}
