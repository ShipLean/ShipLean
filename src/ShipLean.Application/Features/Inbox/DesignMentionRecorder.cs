using System.Data.Common;
using Dapper;
using ShipLean.Contracts.Inbox;

namespace ShipLean.Application.Features.Inbox;

// IDesignMentionRecorder over design_comment_mention, on the comment's own transaction. The candidates are the live members of the
// Feature's project, found the way MentionRecorder finds them.
public sealed class DesignMentionRecorder(TimeProvider clock) : IDesignMentionRecorder
{
    public async Task RecordAsync(
        DbTransaction transaction, Guid designCommentId, Guid workItemId, string body, Guid? authorUserId,
        CancellationToken cancellationToken = default)
    {
        var mentioned = await MentionCandidates.FindAsync(transaction, workItemId, body, authorUserId, null, cancellationToken);
        if (mentioned.Count == 0)
        {
            return;
        }

        await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO design_comment_mention (id, design_comment_id, work_item_id, user_id, state, created_at)
            SELECT m.id, @designCommentId, @workItemId, m.user_id, 'open', @now
            FROM unnest(@ids, @userIds) AS m (id, user_id)
            ON CONFLICT (design_comment_id, user_id) DO NOTHING
            """,
            new
            {
                designCommentId, workItemId, now = clock.GetUtcNow(),
                ids = mentioned.Select(_ => Guid.NewGuid()).ToArray(), userIds = mentioned.ToArray(),
            },
            transaction,
            cancellationToken: cancellationToken));
    }
}
