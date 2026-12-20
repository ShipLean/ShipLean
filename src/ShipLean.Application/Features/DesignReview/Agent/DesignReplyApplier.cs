using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.DesignReview.Agent;

// Stores an agent's reply (C5) inside the caller's transaction: a reply per comment, posted as the agent on the design's live version, and the comment resolved in the
// version the batch returned (the live one when no version came back, D17) when the agent says it made the change. A comment the agent says it did not change stays open
// with its reply. With a batch, a reply is accepted for any top-level comment that was offered in it: one stamped with the batch, or an open one sent in an earlier batch (a
// re-sent item keeps its original batch_id). Without a batch (an agent over MCP) any comment of the design may be answered. The caller raises the events.
[RegisterPerRequest]
public sealed class DesignReplyApplier(TimeProvider clock)
{
    private const string LiveSql = "SELECT id FROM attachment WHERE work_item_id = @featureId AND name = @name AND design AND archived_at IS NULL";

    private const string ReturnedSql = "SELECT returned_attachment_id FROM design_batch WHERE id = @batchId";

    private const string CommentsSql =
        """
        SELECT id, batch_id AS batchId, resolved_at IS NULL AS open
        FROM design_comment
        WHERE id = ANY(@ids) AND work_item_id = @featureId AND design_name = @name AND parent_id IS NULL AND archived_at IS NULL
        """;

    private const string InsertSql =
        """
        INSERT INTO design_comment (id, work_item_id, design_name, attachment_id, parent_id, author_id, by_agent, body, created_at, batch_id)
        VALUES (@id, @featureId, @name, @liveId, @commentId, NULL, true, @body, @now, @batchId)
        """;

    private const string ResolveSql =
        """
        UPDATE design_comment SET resolved_at = @now, resolved_by = NULL, resolved_by_agent = true, resolved_in_attachment_id = @inId
        WHERE id = @commentId AND resolved_at IS NULL
        """;

    // requireAll refuses the whole reply, before anything is written, when it answers a comment that was not offered.
    public async Task<DesignReplyOutcome> ApplyAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid featureId, string designName, Guid? batchId, DesignAgentReply reply, bool requireAll, CancellationToken cancellationToken)
    {
        var live = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(LiveSql, new { featureId, name = designName }, transaction, cancellationToken: cancellationToken))
            ?? throw ApiException.NotADesign("That file is not marked as a design to review.");
        var returned = batchId is { } id
            ? await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(ReturnedSql, new { batchId = id }, transaction, cancellationToken: cancellationToken))
            : null;
        var resolveIn = returned ?? live;

        var ids = reply.Replies.Select(r => r.Comment).ToArray();
        var comments = (await connection.QueryAsync<CommentRow>(new CommandDefinition(CommentsSql, new { ids, featureId, name = designName }, transaction, cancellationToken: cancellationToken)))
            .ToDictionary(c => c.Id);
        bool Offered(CommentRow row) => batchId is null || row.BatchId == batchId || (row.BatchId is not null && row.Open);
        var notOffered = reply.Replies.Where(r => !comments.TryGetValue(r.Comment, out var row) || !Offered(row)).Select(r => r.Comment).ToList();
        if (requireAll && notOffered.Count > 0)
        {
            throw ApiException.Validation($"Comment {notOffered[0]} is not a comment on this design that was sent to the agent.", "replies");
        }

        var now = clock.GetUtcNow();
        var replied = 0;
        var resolved = 0;
        foreach (var item in reply.Replies.Where(r => !notOffered.Contains(r.Comment)))
        {
            var row = comments[item.Comment];
            await connection.ExecuteAsync(new CommandDefinition(
                InsertSql,
                new { id = Guid.NewGuid(), featureId, name = designName, liveId = live, commentId = item.Comment, body = item.Reply, now, batchId = batchId ?? row.BatchId },
                transaction, cancellationToken: cancellationToken));
            replied++;
            if (item.Changed)
            {
                resolved += await connection.ExecuteAsync(new CommandDefinition(ResolveSql, new { commentId = item.Comment, now, inId = resolveIn }, transaction, cancellationToken: cancellationToken));
            }
        }

        return new DesignReplyOutcome(replied, resolved, notOffered);
    }

    private sealed record CommentRow(Guid Id, Guid? BatchId, bool Open);
}
