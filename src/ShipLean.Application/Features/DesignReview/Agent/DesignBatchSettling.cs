using Dapper;
using Npgsql;
using ShipLean.Contracts.Agents;

namespace ShipLean.Application.Features.DesignReview.Agent;

// A design's open batches (sending or working) and when they stop being open. A batch is open only while its session is the design's live one (C5): a working batch
// whose session is gone, or a sending batch with no session after a minute, reads as failed and its items go back to unsent. Both the page's read and Send settle
// them first, so design_agent_busy always clears.
public static class DesignBatchSettling
{
    public static readonly TimeSpan SendingGrace = TimeSpan.FromMinutes(1);

    public const string SessionGoneDetail = "The agent's session ended before it returned a version.";
    public const string SessionEndedDetail = "The session was ended.";
    public const string NeverStartedDetail = "The batch never reached an agent session.";

    private const string OpenRowsSql =
        "SELECT id, state, agent_session_id AS sessionId, created_at AS createdAt FROM design_batch WHERE work_item_id = @featureId AND design_name = @name AND state IN ('sending', 'working')";

    // Fails one batch and puts its items back to unsent, but only while it still has the state and session the caller read: a batch that moved on since (it just went
    // working, or End failed it) is left as it is. Returns how many it failed.
    private const string SettleSql =
        """
        WITH failed AS (
            UPDATE design_batch SET state = 'failed', detail = @detail, finished_at = @now
            WHERE id = @id AND state = @seenState AND agent_session_id IS NOT DISTINCT FROM @seenSession::uuid
            RETURNING id),
        answers AS (UPDATE design_answer SET batch_id = NULL WHERE batch_id IN (SELECT id FROM failed) RETURNING id),
        comments AS (UPDATE design_comment SET batch_id = NULL WHERE batch_id IN (SELECT id FROM failed) RETURNING id)
        SELECT count(*)::int FROM failed
        """;

    // End session: fails every open batch of the design, live or not, and marks every batch of the design (the closed ones too) as before the end, which is what the
    // page reads instead of comparing the detail text.
    private const string EndSql =
        """
        WITH failed AS (
            UPDATE design_batch SET state = 'failed', detail = @detail, finished_at = @now, session_ended_at = @now
            WHERE work_item_id = @featureId AND design_name = @name AND state IN ('sending', 'working')
            RETURNING id),
        marked AS (
            UPDATE design_batch SET session_ended_at = @now
            WHERE work_item_id = @featureId AND design_name = @name AND state NOT IN ('sending', 'working') AND session_ended_at IS NULL
            RETURNING id),
        answers AS (UPDATE design_answer SET batch_id = NULL WHERE batch_id IN (SELECT id FROM failed) RETURNING id),
        comments AS (UPDATE design_comment SET batch_id = NULL WHERE batch_id IN (SELECT id FROM failed) RETURNING id)
        SELECT count(*)::int FROM failed
        """;

    private const string EndedSql = "SELECT session_ended_at IS NOT NULL FROM design_batch WHERE id = @id";

    private const string OpenSql = "SELECT EXISTS (SELECT 1 FROM design_batch WHERE work_item_id = @featureId AND design_name = @name AND state IN ('sending', 'working'))";

    // Reads the open batches first, then asks for the live session, then fails only the rows that are still as they were read: whatever happened in between (the batch
    // went working on a session that did not exist at the read, End ran) wins.
    public static async Task<int> SettleAsync(
        NpgsqlConnection connection, NpgsqlTransaction? transaction, IDesignSessions sessions, Guid featureId, string name, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var open = (await connection.QueryAsync<OpenRow>(new CommandDefinition(OpenRowsSql, new { featureId, name }, transaction, cancellationToken: cancellationToken))).ToList();
        if (open.Count == 0)
        {
            return 0;
        }

        var live = await sessions.LiveAsync(featureId, name, cancellationToken);
        var failed = 0;
        foreach (var row in open)
        {
            var stale = row.SessionId is null ? new DateTimeOffset(DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc)) < now - SendingGrace : row.SessionId != live?.SessionId;
            if (!stale)
            {
                continue;
            }

            failed += await connection.QuerySingleAsync<int>(new CommandDefinition(
                SettleSql,
                new { id = row.Id, seenState = row.State, seenSession = row.SessionId, now, detail = row.SessionId is null ? NeverStartedDetail : SessionGoneDetail },
                transaction, cancellationToken: cancellationToken));
        }

        return failed;
    }

    public static Task<int> FailOpenAsync(NpgsqlConnection connection, Guid featureId, string name, DateTimeOffset now, CancellationToken cancellationToken)
        => connection.QuerySingleAsync<int>(new CommandDefinition(EndSql, new { featureId, name, now, detail = SessionEndedDetail }, cancellationToken: cancellationToken));

    public static Task<bool> HasOpenAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid featureId, string name, CancellationToken cancellationToken)
        => connection.QuerySingleAsync<bool>(new CommandDefinition(OpenSql, new { featureId, name }, transaction, cancellationToken: cancellationToken));

    // True when End session ran after this batch was sent.
    public static Task<bool> EndedAsync(NpgsqlConnection connection, Guid batchId, CancellationToken cancellationToken)
        => connection.QuerySingleAsync<bool>(new CommandDefinition(EndedSql, new { id = batchId }, cancellationToken: cancellationToken));

    // True when an open batch of the design is on this session.
    public static Task<bool> HasOpenOnSessionAsync(NpgsqlConnection connection, Guid featureId, string name, Guid sessionId, CancellationToken cancellationToken)
        => connection.QuerySingleAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM design_batch WHERE work_item_id = @featureId AND design_name = @name AND agent_session_id = @sessionId AND state IN ('sending', 'working'))",
            new { featureId, name, sessionId }, cancellationToken: cancellationToken));

    private sealed record OpenRow(Guid Id, string State, Guid? SessionId, DateTime CreatedAt);
}
