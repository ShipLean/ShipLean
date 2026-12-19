namespace ShipLean.Application.Features.DesignReview.Agent;

// What applying an agent's reply did: how many comments got a reply, how many of them it resolved, and the ids the batch never offered (their replies are not stored).
public sealed record DesignReplyOutcome(int Replied, int Resolved, IReadOnlyList<Guid> NotOffered);
