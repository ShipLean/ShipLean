namespace ShipLean.Contracts.DesignReview;

// The agent's JSON: the fenced shiplean-design-reply block that ends its turn, one item per comment it was sent.
public sealed record DesignAgentReply(IReadOnlyList<DesignAgentReplyItem> Replies, string? Summary);
