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

    // Fails every open batch of the design whose session is not the live one and puts its items back to unsent. Returns how many it failed.
    private const string SettleSql =
        """
        WITH failed AS (
            UPDATE design_batch SET state = 'failed', detail = CASE WHEN agent_session_id IS NULL THEN @neverStarted ELSE @sessionGone END, finished_at = @now
            WHERE work_item_id = @featureId AND design_name = @name AND state IN ('sending', 'working')
              AND ((agent_session_id IS NULL AND created_at < @now - @grace) OR (agent_session_id IS NOT NULL AND agent_session_id IS DISTINCT FROM @liveSessionId))
            RETURNING id),
        answers AS (UPDATE design_answer SET batch_id = NULL WHERE batch_id IN (SELECT id FROM failed) RETURNING id),
        comments AS (UPDATE design_comment SET batch_id = NULL WHERE batch_id IN (SELECT id FROM failed) RETURNING id)
        SELECT count(*)::int FROM failed
        """;

    // End session: fails every open batch of the design, live or not.
    private const string EndSql =
        """
        WITH failed AS (
            UPDATE design_batch SET state = 'failed', detail = @detail, finished_at = @now
            WHERE work_item_id = @featureId AND design_name = @name AND state IN ('sending', 'working')
            RETURNING id),
        answers AS (UPDATE design_answer SET batch_id = NULL WHERE batch_id IN (SELECT id FROM failed) RETURNING id),
        comments AS (UPDATE design_comment SET batch_id = NULL WHERE batch_id IN (SELECT id FROM failed) RETURNING id)
        SELECT count(*)::int FROM failed
        """;

    private const string OpenSql = "SELECT EXISTS (SELECT 1 FROM design_batch WHERE work_item_id = @featureId AND design_name = @name AND state IN ('sending', 'working'))";

    public static Task<int> SettleAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid featureId, string name, DesignSessionLive? live, DateTimeOffset now, CancellationToken cancellationToken)
        => connection.QuerySingleAsync<int>(new CommandDefinition(
            SettleSql,
            new { featureId, name, now, grace = SendingGrace, liveSessionId = live?.SessionId, neverStarted = NeverStartedDetail, sessionGone = SessionGoneDetail },
            transaction, cancellationToken: cancellationToken));

    public static Task<int> FailOpenAsync(NpgsqlConnection connection, Guid featureId, string name, DateTimeOffset now, CancellationToken cancellationToken)
        => connection.QuerySingleAsync<int>(new CommandDefinition(EndSql, new { featureId, name, now, detail = SessionEndedDetail }, cancellationToken: cancellationToken));

    public static Task<bool> HasOpenAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid featureId, string name, CancellationToken cancellationToken)
        => connection.QuerySingleAsync<bool>(new CommandDefinition(OpenSql, new { featureId, name }, transaction, cancellationToken: cancellationToken));
}
