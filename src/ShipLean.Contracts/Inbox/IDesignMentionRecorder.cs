using System.Data.Common;

namespace ShipLean.Contracts.Inbox;

// Records the @mentions in a design comment or reply, on the comment's own transaction. A person never mentions themselves. A
// design comment cannot be edited, so there is no reconcile.
public interface IDesignMentionRecorder
{
    Task RecordAsync(
        DbTransaction transaction, Guid designCommentId, Guid workItemId, string body, Guid? authorUserId,
        CancellationToken cancellationToken = default);
}
