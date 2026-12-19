namespace ShipLean.Contracts.DesignReview;

// A comment on a design version. ByAgent is true for the agent's own comment; Resolved is null while it is open. Sent is true once a batch carried it.
// The anchor's Name, Quote and Snippet come from the page: show them as text only.
public sealed record DesignCommentDto(
    Guid Id,
    Guid AttachmentId,
    int Version,
    DesignAnchor Anchor,
    string Body,
    string Author,
    bool ByAgent,
    string CreatedLabel,
    bool Sent,
    DesignResolvedDto? Resolved,
    IReadOnlyList<DesignReplyDto> Replies);
