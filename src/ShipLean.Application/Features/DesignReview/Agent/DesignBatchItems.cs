using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview.Agent;

public sealed record DesignBatchAnswer(Guid Id, string? Question, string Value, string Label, string Author);

// Kept is true when the reply is one of this batch's items; a reply that is not kept is shown only as the thread's context.
public sealed record DesignBatchReply(Guid Id, string Author, bool ByAgent, string Body, bool Kept);

// One comment with its replies. Kept is true when the comment itself is one of this batch's items; a comment that is not kept is here because one of its replies is.
public sealed record DesignBatchThread(Guid Id, string Author, int Version, DesignAnchor Anchor, string Body, bool Kept, IReadOnlyList<DesignBatchReply> Replies);

// What a batch carries. StampedAnswers and StampedComments are the ids whose batch_id is set to the batch: the ones not sent before. Anything else the batch holds was
// already sent and is offered again (an older open comment, or everything when a fresh session starts) and keeps the batch it first went in.
public sealed record DesignBatchItems(
    IReadOnlyList<DesignBatchAnswer> Answers, IReadOnlyList<DesignBatchThread> Threads, IReadOnlyList<Guid> StampedAnswers, IReadOnlyList<Guid> StampedComments)
{
    public int Count => Answers.Count + Threads.Sum(t => (t.Kept ? 1 : 0) + t.Replies.Count(r => r.Kept));
}
