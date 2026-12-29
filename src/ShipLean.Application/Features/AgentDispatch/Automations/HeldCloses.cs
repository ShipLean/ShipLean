using System.Data.Common;
using Dapper;
using Npgsql;
using ShipLean.Contracts.Automations;

namespace ShipLean.Application.Features.AgentDispatch.Automations;

// A merged pull request's close that waits for the agent. It is kept on the run that holds the item, and the settler applies it
// when the run ends, if the close rule still says so.
public sealed class HeldCloses(NpgsqlDataSource dataSource, TimeProvider time) : IHeldCloses
{
    private const string HoldSql =
        $"""
        UPDATE automation_run SET pending_close_webhook = @webhook
        WHERE id IN (SELECT r.id FROM automation_run r LEFT JOIN agent_session s ON s.id = r.session_id
                     WHERE r.work_item_id = @workItemId AND {AutomationRunSql.Held})
        """;

    // The close rule, the only copy: the webhook asks it before it closes, and the settler before it applies a kept close.
    private const string DueSql =
        """
        SELECT done.id
        FROM work_item w
        JOIN state s ON s.id = w.state_id
        CROSS JOIN LATERAL (
            SELECT d.id FROM state d
            WHERE d.project_id = w.project_id AND d.type = w.type AND d.category = 'completed' AND d.archived_at IS NULL
            ORDER BY d.sort_order, d.id LIMIT 1) done
        CROSS JOIN LATERAL (
            SELECT count(*) FILTER (WHERE ls.state IS NULL OR ls.state = 'open')::int AS pending,
                   count(*) FILTER (WHERE ls.state = 'merged')::int AS merged
            FROM work_item_link l LEFT JOIN link_state ls ON ls.url_key = link_url_key(l.url)
            WHERE l.source_id = w.id AND l.link_type = 'url' AND l.archived_at IS NULL
              AND link_url_key(l.url) ~ '/(pull|merge_requests)/[0-9]+$') pulls
        WHERE w.id = @workItemId AND s.category NOT IN ('completed', 'removed') AND pulls.pending = 0 AND pulls.merged > 0
        """;

    public async Task<bool> HoldAsync(Guid workItemId, string webhook, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        // The item first, so a move that is claiming a run right now is waited for, then the run, so an end or a start is.
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT 1 FROM work_item WHERE id = @workItemId FOR UPDATE", new { workItemId }, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT 1 FROM automation_run WHERE work_item_id = @workItemId AND ended_at IS NULL FOR UPDATE",
            new { workItemId }, transaction, cancellationToken: cancellationToken));
        // A statement of its own, so it sees what committed while this waited. A later close replaces an earlier one: the
        // settler notices a close that arrives while it works only by the value changing.
        var held = await connection.ExecuteAsync(new CommandDefinition(
            HoldSql, new { workItemId, webhook, now = time.GetUtcNow() }, transaction, cancellationToken: cancellationToken)) == 1;
        await transaction.CommitAsync(cancellationToken);
        return held;
    }

    public Task<Guid?> StillDueAsync(Guid workItemId, DbTransaction transaction, CancellationToken cancellationToken = default)
        => transaction.Connection!.QuerySingleOrDefaultAsync<Guid?>(
            new CommandDefinition(DueSql, new { workItemId }, transaction, cancellationToken: cancellationToken));
}
