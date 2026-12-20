namespace ShipLean.Application.Features.DesignReview.Agent;

// What a batch carries. StampedAnswers and StampedComments are the ids whose batch_id is set to the batch: the ones not sent before. Anything else the batch holds was
// already sent and is offered again (an older open comment, or everything when a fresh session starts) and keeps the batch it first went in.
public sealed record DesignBatchItems(
    IReadOnlyList<DesignBatchAnswer> Answers, IReadOnlyList<DesignBatchThread> Threads, IReadOnlyList<Guid> StampedAnswers, IReadOnlyList<Guid> StampedComments)
{
    public int Count => Answers.Count + Threads.Sum(t => (t.Kept ? 1 : 0) + t.Replies.Count(r => r.Kept));
}
