namespace ShipLean.Contracts.DesignReview;

// A reply on a design comment.
public sealed record DesignReplyDto(Guid Id, string Body, string Author, bool ByAgent, string CreatedLabel, bool Sent);
