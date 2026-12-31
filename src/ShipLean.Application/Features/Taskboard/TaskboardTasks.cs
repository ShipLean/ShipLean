using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.Identity;
using ShipLean.Contracts.WorkItems.Reads.Tree;
using ShipLean.Core;

namespace ShipLean.Application.Features.Taskboard;

// The tasks on a sprint's Taskboard: the live tasks under the sprint's stories and bugs, and the unparented tasks scheduled
// into the sprint. Ordered like the store's cell peers (`column_order NULLS LAST, id`); those only compare within one (state, parent) cell, which is how callers group them.
[RegisterPerRequest]
public sealed class TaskboardTasks(NpgsqlDataSource dataSource, TimeProvider time)
{
    public Task<IReadOnlyList<StackRowDto>> ForSprintAsync(Guid projectId, Guid sprintId, IReadOnlyCollection<Guid> parentIds, CancellationToken cancellationToken)
        => ForParentsAsync(projectId, parentIds, sprintId, cancellationToken);

    // The No Feature board's tasks: those under its stories and bugs, and its loose tasks, whatever sprint they are on. A
    // loose task comes back without a parent, also when it still has a Removed one.
    public async Task<IReadOnlyList<StackRowDto>> ForNoFeatureAsync(Guid projectId, IReadOnlyCollection<Guid> parentIds, IReadOnlySet<Guid> looseIds, CancellationToken cancellationToken)
    {
        var rows = await QueryAsync(projectId, parentIds, looseIds, null, cancellationToken);
        return [.. rows.Select(row => looseIds.Contains(row.Id) ? row with { Parent = null } : row)];
    }

    // The live tasks under the parents; with a sprint, also the unparented tasks scheduled into it.
    public Task<IReadOnlyList<StackRowDto>> ForParentsAsync(Guid projectId, IReadOnlyCollection<Guid> parentIds, Guid? sprintId, CancellationToken cancellationToken)
        => QueryAsync(projectId, parentIds, [], sprintId, cancellationToken);

    private async Task<IReadOnlyList<StackRowDto>> QueryAsync(Guid projectId, IReadOnlyCollection<Guid> parentIds, IReadOnlyCollection<Guid> taskIds, Guid? sprintId, CancellationToken cancellationToken)
    {
        var sql =
            $"""
            SELECT w.id, w.key, w.title, w.story_points AS points, w.changed_at AS changedAt,
                   s.id AS stateId, s.name AS stateName, s.category AS stateCategory,
                   sp.id AS sprintId, sp.name AS sprintName, to_char(sp.start_date, 'YYYY-MM-DD') AS sprintStart, to_char(sp.end_date, 'YYYY-MM-DD') AS sprintEnd,
                   u.id AS assigneeId, u.name AS assigneeName, u.initials AS assigneeInitials, u.avatar_colour AS assigneeColour,
                   {UserRefs.PhotoUrlSql} AS assigneePhotoUrl,
                   p.id AS parentId, p.key AS parentKey, p.type AS parentType, p.title AS parentTitle,
                   w.tags AS tags, w.revision AS revision
            FROM work_item w
            JOIN state s ON s.id = w.state_id
            LEFT JOIN sprint sp ON sp.id = w.sprint_id
            LEFT JOIN app_user u ON u.id = w.assigned_to
            LEFT JOIN work_item p ON p.id = w.parent_id AND p.project_id = w.project_id
            WHERE w.project_id = @projectId AND w.type = 'task' AND s.category <> 'removed'
              AND (w.parent_id = ANY(@parentIds) OR w.id = ANY(@taskIds) OR (@sprintId::uuid IS NOT NULL AND w.parent_id IS NULL AND w.sprint_id = @sprintId))
            ORDER BY w.column_order NULLS LAST, w.id
            """;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<TaskboardTaskRow>(new CommandDefinition(sql, new { projectId, sprintId, parentIds = parentIds.ToArray(), taskIds = taskIds.ToArray() }, cancellationToken: cancellationToken));
        var today = SprintLabels.Today(time);
        return [.. rows.Select(row => row.ToRow(today))];
    }
}
