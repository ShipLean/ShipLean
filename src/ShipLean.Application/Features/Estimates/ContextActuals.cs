using System.Data.Common;
using Dapper;
using Npgsql;
using ShipLean.Application.Plans;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.WorkItems.Estimates;

namespace ShipLean.Application.Features.Estimates;

// What tasks really used, over task_context_report (SHIP-177 contract C9). One row per report; none is ever changed.
public sealed class ContextActuals(NpgsqlDataSource dataSource, TimeProvider clock) : IContextActuals
{
    private const int MedianWindow = 30;
    private const int MedianMinimum = 10;

    // Each finished task of the project with a measured number, the last finished first. A task's number is its largest
    // measured report. A task with no move into Completed in its history (it was created there) counts from when it was made.
    private const string Finished =
        """
        SELECT w.tags, a.used_k AS usedK
        FROM work_item w
        JOIN state s ON s.id = w.state_id
        JOIN LATERAL (SELECT max(used_k) AS used_k FROM task_context_report WHERE work_item_id = w.id AND measured) a ON a.used_k IS NOT NULL
        LEFT JOIN LATERAL (
            SELECT max(r.changed_at) AS at
            FROM revision r
            CROSS JOIN LATERAL jsonb_array_elements(r.changes) AS c(value)
            JOIN state t ON t.id::text = (c.value -> 'to') #>> '{}'
            WHERE r.work_item_id = w.id AND c.value ->> 'field' = @stateField AND t.category = 'completed') f ON true
        WHERE w.project_id = @projectId AND w.type = 'task' AND s.category = 'completed'
        ORDER BY coalesce(f.at, w.created_at) DESC, w.number DESC
        """;

    public async Task RecordAsync(Guid taskId, ContextReport report, DbTransaction transaction, CancellationToken cancellationToken = default)
        => await transaction.Connection!.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO task_context_report (id, work_item_id, used_k, start_k, measured, compactions, reported_at)
            VALUES (@id, @taskId, @UsedK, @StartK, @Measured, @Compactions, @reportedAt)
            """,
            new { id = Guid.CreateVersion7(), taskId, report.UsedK, report.StartK, report.Measured, report.Compactions, reportedAt = clock.GetUtcNow().ToUniversalTime() },
            transaction, cancellationToken: cancellationToken));

    public async Task<IReadOnlyDictionary<Guid, ContextReport>> ForAsync(IReadOnlyCollection<Guid> taskIds, CancellationToken cancellationToken = default)
    {
        if (taskIds.Count == 0)
        {
            return new Dictionary<Guid, ContextReport>();
        }

        // The whole of one report: a measured one before a guess, then the largest, then the latest.
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ReportRow>(new CommandDefinition(
            """
            SELECT DISTINCT ON (work_item_id) work_item_id AS taskId, used_k AS usedK, start_k AS startK, measured, compactions
            FROM task_context_report
            WHERE work_item_id = ANY(@ids)
            ORDER BY work_item_id, measured DESC, used_k DESC, reported_at DESC
            """,
            new { ids = taskIds.Distinct().ToArray() }, cancellationToken: cancellationToken));
        return rows.ToDictionary(r => r.TaskId, r => new ContextReport(r.UsedK, r.StartK, r.Measured, r.Compactions));
    }

    public async Task<IReadOnlyDictionary<string, RoleMedian>> MediansAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<(string[] Tags, int UsedK)>(new CommandDefinition(
            Finished, new { projectId, stateField = FieldIds.State }, cancellationToken: cancellationToken));
        return rows
            .Select(row => (Role: PlanTags.Parse(row.Tags).Model, row.UsedK))
            .Where(task => task.Role is not null)
            .GroupBy(task => task.Role!, task => task.UsedK)
            .Select(role => (Role: role.Key, Used: role.Take(MedianWindow).Order().ToList()))
            .Where(role => role.Used.Count >= MedianMinimum)
            .ToDictionary(role => role.Role, role => new RoleMedian(Median(role.Used), role.Used.Count));
    }

    // Of an ordered list; half way between the middle two rounds up.
    private static int Median(List<int> ordered)
        => (ordered[(ordered.Count - 1) / 2] + ordered[ordered.Count / 2] + 1) / 2;

    private sealed record ReportRow(Guid TaskId, int UsedK, int? StartK, bool Measured, int? Compactions);
}
