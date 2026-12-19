namespace ShipLean.Application.Features.DesignReview.Agent;

// Kept is true when the reply is one of this batch's items; a reply that is not kept is shown only as the thread's context.
public sealed record DesignBatchReply(Guid Id, string Author, bool ByAgent, string Body, bool Kept);
