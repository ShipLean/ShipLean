namespace ShipLean.Contracts.DesignReview;

// Body of POST api/work-items/{id}/design/answers. For a D or Q ask the stored label is the ask's own option text for Value, never Label.
public sealed record DesignAnswerRequest(string DesignName, Guid AttachmentId, string? Question, string Value, string Label);
