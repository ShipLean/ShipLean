namespace ShipLean.Contracts.DesignReview;

// How many comments got a reply, and how many of those the agent resolved.
public sealed record DesignRepliedDto(int Replied, int Resolved);
