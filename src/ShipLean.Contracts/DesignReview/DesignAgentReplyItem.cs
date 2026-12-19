namespace ShipLean.Contracts.DesignReview;

// The agent's answer to one comment. Changed is true when it made the change (the comment is resolved in the new version), false when it did not or asks a question back (the comment stays open).
public sealed record DesignAgentReplyItem(Guid Comment, bool Changed, string Reply);
