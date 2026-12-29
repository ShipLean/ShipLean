using System.Data.Common;
using System.Text.Json;
using Dapper;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Automations;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// The writes that move a run through its life. Each is one conditional UPDATE, so a second caller changes nothing it should not.
internal static class AutomationRunWrites
{
    // False when the run had already ended: the first reason stays. A null argument keeps what the run already has.
    public static async Task<bool> EndAsync(
        DbTransaction transaction, Guid runId, AutomationEndReason reason, DateTimeOffset at, string? nextStateText = null, Guid? nextStateId = null, AgentStartBlock? block = null)
        => await transaction.Connection!.ExecuteAsync(
            """
            UPDATE automation_run SET status = 'ended', ended_at = @at, end_reason = @reason, next_state_text = coalesce(@nextStateText, next_state_text),
                   next_state_id = coalesce(@nextStateId, next_state_id), block = coalesce(@block, block)
            WHERE id = @runId AND ended_at IS NULL
            """,
            new { runId, reason = CamelCase(reason), at = at.ToUniversalTime(), nextStateText, nextStateId, block = block is { } value ? CamelCase(value) : null },
            transaction) == 1;

    // Ends the run as notStarted only while it is still claimed, so a late failure never ends a run that did start. False also
    // for a claim that keeps a merged pull request's close: it keeps the block, and the caller has the settler finish it.
    public static async Task<bool> EndClaimedAsync(DbTransaction transaction, Guid runId, AgentStartBlock? block, DateTimeOffset at)
    {
        var values = new { runId, reason = CamelCase(AutomationEndReason.NotStarted), at = at.ToUniversalTime(), block = block is { } value ? CamelCase(value) : null };
        var ended = await transaction.Connection!.ExecuteAsync(
            """
            UPDATE automation_run SET status = 'ended', ended_at = @at, end_reason = @reason, block = @block
            WHERE id = @runId AND status = 'claimed' AND pending_close_webhook IS NULL
            """,
            values, transaction) == 1;
        if (!ended)
        {
            await transaction.Connection!.ExecuteAsync(
                "UPDATE automation_run SET block = coalesce(@block, block) WHERE id = @runId AND status = 'claimed'", values, transaction);
        }

        return ended;
    }

    public static async Task<bool> MarkRunningAsync(DbTransaction transaction, Guid runId, Guid sessionId)
        => await transaction.Connection!.ExecuteAsync(
            "UPDATE automation_run SET status = 'running', session_id = @sessionId WHERE id = @runId AND status = 'claimed'",
            new { runId, sessionId }, transaction) == 1;

    // Keeps what the agent answered, also on a run that has ended. An open run starts settling; a second call leaves its start time.
    public static async Task MarkSettlingAsync(DbTransaction transaction, Guid sessionId, ClosingState closing, DateTimeOffset at)
        => await transaction.Connection!.ExecuteAsync(
            """
            UPDATE automation_run SET closing_kind = @kind, next_state_text = @name,
                   status = CASE WHEN ended_at IS NULL THEN 'settling' ELSE status END,
                   phase = CASE WHEN ended_at IS NULL THEN 'finishing' ELSE phase END,
                   settling_at = CASE WHEN ended_at IS NULL THEN coalesce(settling_at, @at) ELSE settling_at END
            WHERE session_id = @sessionId
            """,
            new { sessionId, kind = CamelCase(closing.Kind), name = closing.Name, at = at.ToUniversalTime() },
            transaction);

    // Brings a running run's phase up to its live session; returns the item when the phase changed. The session row is share
    // locked first, so two notifications that cross both read its latest state and the phase never goes back.
    public static async Task<Guid?> MovePhaseAsync(DbConnection connection, Guid sessionId)
        => await connection.QuerySingleOrDefaultAsync<Guid?>(
            """
            WITH s AS (
                SELECT id, CASE state WHEN 'submitted' THEN 'starting' WHEN 'working' THEN 'working' WHEN 'inputRequired' THEN 'waiting' END AS phase
                FROM agent_session WHERE id = @sessionId FOR SHARE
            )
            UPDATE automation_run r SET phase = s.phase FROM s
            WHERE r.session_id = s.id AND r.status = 'running' AND s.phase IS NOT NULL AND r.phase <> s.phase
            RETURNING r.work_item_id
            """,
            new { sessionId });

    private static string CamelCase<T>(T value)
        where T : struct, Enum
        => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
