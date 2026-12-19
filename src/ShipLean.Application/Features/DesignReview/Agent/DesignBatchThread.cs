using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Agent;

// One comment with its replies. Kept is true when the comment itself is one of this batch's items; a comment that is not kept is here because one of its replies is.
public sealed record DesignBatchThread(Guid Id, string Author, int Version, DesignAnchor Anchor, string Body, bool Kept, IReadOnlyList<DesignBatchReply> Replies);
