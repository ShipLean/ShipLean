namespace ShipLean.Contracts.DesignReview;

// Body of POST api/work-items/{id}/design/comments.
public sealed record DesignCommentRequest(string DesignName, Guid AttachmentId, DesignAnchor Anchor, string Body);
