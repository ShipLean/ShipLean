using ShipLean.Application.Features.WorkItems.Reads.Tree;
using ShipLean.Contracts.Backlog;
using ShipLean.Contracts.Refs;
using Dapper;
using Npgsql;

namespace ShipLean.Application.Features.Mcp.Backlog;

// The SQL behind the Backlog tools that no shared read answers (sprint outcomes are ISprintMetrics.GetSprintItemsAsync). Callers resolve and check access first. Points, burndown
// and velocity come from ISprintMetrics, the stack and roll-ups from IWorkTreeReads, never from here.
public sealed class BacklogReads(NpgsqlDataSource dataSource) : ISprintFeatureReads
{
    // The item right after the given one in the project's backlog order, leaving out the item being moved; null when the
    // given item is last. Removed items still hold a place in the order, so they count.
    public async Task<Guid?> NextAfterAsync(Guid projectId, Guid itemId, Guid movingId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            """
            SELECT n.id FROM work_item n
            WHERE n.project_id = @projectId AND n.id <> @movingId
              AND n.backlog_order > (SELECT w.backlog_order FROM work_item w WHERE w.id = @itemId)
            ORDER BY n.backlog_order COLLATE "C", n.id
            LIMIT 1
            """,
            new { projectId, itemId, movingId }, cancellationToken: cancellationToken));
    }

    // The open Tasks under any of the items whose own estimate is over the limit, biggest first: the first `limit` of them,
    // and how many there are in all. A Task under two of the items (nested Features) is one Task.
    public async Task<OversizedTasks> OversizedTasksAsync(
        Guid projectId, IReadOnlyCollection<Guid> itemIds, long over, int limit, CancellationToken cancellationToken = default)
    {
        if (itemIds.Count == 0)
        {
            return new OversizedTasks(0, []);
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<OversizedRow>(new CommandDefinition(
            $"""
            {TreeSql.DescendantsCte}
            SELECT w.id, w.key, w.title, s.name AS state, count(*) OVER()::int AS total
            FROM work_item w JOIN state s ON s.id = w.state_id
            WHERE w.id IN (SELECT id FROM tree) AND w.type = 'task' AND {TreeSql.Open} AND w.estimate_tokens > @over
            ORDER BY w.estimate_tokens DESC, {TreeSql.StackOrder}
            LIMIT @limit
            """,
            new { projectId, roots = itemIds.ToArray(), over, limit }, cancellationToken: cancellationToken))).ToList();
        return new OversizedTasks(rows.Count == 0 ? 0 : rows[0].Total, [.. rows.Select(r => new OversizedTask(r.Id, r.Key, r.Title, r.State))]);
    }

    private sealed record OversizedRow(Guid Id, string Key, string Title, string State, int Total);

    // The features that hold the sprint's story-level items (their direct parents), by key.
    public async Task<IReadOnlyList<SprintFeature>> FeaturesAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<SprintFeature>(new CommandDefinition(
            """
            SELECT DISTINCT p.id, p.key, p.title, p.number
            FROM work_item w
            JOIN state s ON s.id = w.state_id AND s.category <> 'removed'
            JOIN work_item p ON p.id = w.parent_id AND p.type = 'feature'
            WHERE w.sprint_id = @sprintId AND w.type = ANY(@storyLevel)
            ORDER BY p.number
            """,
            new { sprintId, storyLevel = WorkItemTypeRules.StoryLevelDb }, cancellationToken: cancellationToken));
        return [.. rows];
    }
}
