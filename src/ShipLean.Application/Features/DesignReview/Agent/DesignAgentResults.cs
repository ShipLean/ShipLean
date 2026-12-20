using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.DesignReview.Agent;

// IDesignAgentResults (C5): what a design session's activity does to the batch it is working on, in one transaction. The batch is the session's `working` one. A refusal block
// marks it refused, a reply block is applied and marks it returned, anything else fails it; refused and failed put its items back to unsent. The session itself
// is AgentDispatch's: an elicitation has already left it waiting, an error has already failed it. Open pages hear that the batch moved (and, with replies, the comments).
public sealed class DesignAgentResults(NpgsqlDataSource dataSource, DesignReplyApplier applier, IDesignReviewEvents events, TimeProvider clock) : IDesignAgentResults
{
    public const int MaxDetail = 1000;

    private const string SessionSql =
        "SELECT s.work_item_id AS featureId, s.design_name AS designName, w.project_id AS projectId FROM agent_session s JOIN work_item w ON w.id = s.work_item_id WHERE s.id = @sessionId AND s.mode = 'design'";

    private const string BatchSql =
        "SELECT id FROM design_batch WHERE agent_session_id = @sessionId AND state = 'working' ORDER BY created_at DESC, id DESC LIMIT 1 FOR UPDATE";

    private const string ReturnSql = "UPDATE design_batch SET state = 'returned', detail = @detail, finished_at = @now WHERE id = @id";

    private const string EndSql =
        """
        WITH ended AS (UPDATE design_batch SET state = @state, detail = @detail, finished_at = @now WHERE id = @id RETURNING id),
        a AS (UPDATE design_answer SET batch_id = NULL WHERE batch_id IN (SELECT id FROM ended) RETURNING id)
        UPDATE design_comment SET batch_id = NULL WHERE batch_id IN (SELECT id FROM ended)
        """;

    public async Task ActivityAsync(Guid sessionId, string activityType, string body, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var session = await connection.QuerySingleOrDefaultAsync<SessionRow>(new CommandDefinition(SessionSql, new { sessionId }, cancellationToken: cancellationToken));
        if (session?.DesignName is null)
        {
            return;
        }

        var repliesStored = false;
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            var batchId = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(BatchSql, new { sessionId }, transaction, cancellationToken: cancellationToken));
            if (batchId is { } id)
            {
                repliesStored = await SettleAsync(connection, transaction, session, id, activityType, body, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }

        if (repliesStored)
        {
            await events.ChangedAsync(session.ProjectId, session.FeatureId, session.DesignName, DesignReviewChange.Comments, cancellationToken: cancellationToken);
        }

        await events.ChangedAsync(session.ProjectId, session.FeatureId, session.DesignName, DesignReviewChange.Batch, cancellationToken: cancellationToken);
    }

    // True when replies were stored.
    private async Task<bool> SettleAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, SessionRow session, Guid batchId, string activityType, string body, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (DesignRefusalParser.TryParse(body, out var refusal, out var refusalFailure))
        {
            await EndAsync(connection, transaction, batchId, "refused", refusal, now, cancellationToken);
            return false;
        }

        if (activityType == "elicitation" && refusalFailure is null)
        {
            if (!DesignReplyParser.TryParse(body, out var reply, out var replyFailure))
            {
                await EndAsync(connection, transaction, batchId, "failed", replyFailure, now, cancellationToken);
                return false;
            }

            DesignReplyOutcome outcome;
            try
            {
                outcome = await applier.ApplyAsync(connection, transaction, session.FeatureId, session.DesignName!, batchId, reply, requireAll: false, cancellationToken);
            }
            catch (ApiException gone) when (gone.Code == ApiErrorCodes.NotADesign)
            {
                // The design was unmarked or archived while the agent worked (the applier wrote nothing): the batch fails with a reason so the design is not left busy.
                await EndAsync(connection, transaction, batchId, "failed", "The design was unmarked or archived while the agent worked, so its replies were not stored.", now, cancellationToken);
                return false;
            }

            var detail = outcome.NotOffered.Count == 0 ? null : $"The agent answered {outcome.NotOffered.Count} comment(s) that were not in this batch; those replies were not stored.";
            await connection.ExecuteAsync(new CommandDefinition(ReturnSql, new { id = batchId, detail, now }, transaction, cancellationToken: cancellationToken));
            return outcome.Replied > 0;
        }

        var why = refusalFailure
            ?? (activityType == "error" ? $"The agent's session failed: {Shorten(body)}" : "The agent's session ended before it replied.");
        await EndAsync(connection, transaction, batchId, "failed", why, now, cancellationToken);
        return false;
    }

    private static Task EndAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, string state, string detail, DateTimeOffset now, CancellationToken cancellationToken)
        => connection.ExecuteAsync(new CommandDefinition(EndSql, new { id, state, detail, now }, transaction, cancellationToken: cancellationToken));

    private static string Shorten(string text) => text.Length <= MaxDetail ? text : $"{text[..MaxDetail]}…";

    private sealed record SessionRow(Guid FeatureId, string? DesignName, Guid ProjectId);
}
