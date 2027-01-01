using Dapper;
using ShipLean.Application.WorkItems;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.WorkItems;

// What a write must satisfy before it reaches the tables, checked on the change the rules returned. Each failure is the
// ApiException the contract names; the schema's own constraints stay a second line of defence.
internal static class WorkItemChecks
{
    private const long MaxEstimateTokens = 999_000_000_000_000;

    // Whether the write sets points: it asks for a value, even the stored one, or the rules changed it to one. Clearing never counts.
    public static bool SetsPoints(WorkItemSnapshot? before, ProposedChange after, WorkItemChanges? changes)
        => after.Points is not null && (changes?.Points is not null || after.Points != before?.Points);

    public static bool SetsEstimateTokens(WorkItemSnapshot? before, ProposedChange after, WorkItemChanges? changes)
        => after.EstimateTokens is not null && (changes?.EstimateTokens is not null || after.EstimateTokens != before?.EstimateTokens);

    // A project takes estimates in one unit. The two stores skip this for bulk writes, and an import never reaches it.
    public static void CheckUnit(EstimateUnit unit, bool setsPoints, bool setsEstimateTokens)
    {
        if (unit == EstimateUnit.Tokens && setsPoints)
        {
            throw ApiException.Validation("This project estimates in tokens. Send an estimate, such as 60k.", "points");
        }

        if (unit == EstimateUnit.Points && setsEstimateTokens)
        {
            throw ApiException.Validation("This project estimates in story points. Send points.", "estimateTokens");
        }
    }

    public static void CheckEstimateRange(long? estimateTokens)
    {
        if (estimateTokens is < 0 or > MaxEstimateTokens)
        {
            throw ApiException.Validation("An estimate runs from 0 to 999t.", "estimateTokens");
        }
    }

    // With sprints off an item's sprint can be cleared or left as it is, never set. This says whether the write sets one.
    public static bool SetsSprint(WorkItemSnapshot? before, ProposedChange after)
        => after.SprintId is not null && after.SprintId != before?.SprintId;

    // Not part of ValidateAsync: an import still brings sprints in. The setting is read at most once per write, on the write's own
    // connection, not through ISprintsGate, which opens another one.
    public static async Task CheckSprintAssignmentAsync(WriteScope scope, WorkItemSnapshot? before, ProposedChange after, CancellationToken cancellationToken)
    {
        if (!SetsSprint(before, after))
        {
            return;
        }

        if (!scope.SprintsEnabled.TryGetValue(after.ProjectId, out var enabled))
        {
            enabled = await scope.Connection.QuerySingleAsync<bool>(new CommandDefinition(
                "SELECT sprints_enabled FROM project WHERE id = @projectId", new { projectId = after.ProjectId }, scope.Transaction, cancellationToken: cancellationToken));
            scope.SprintsEnabled[after.ProjectId] = enabled;
        }

        if (!enabled)
        {
            throw ApiException.SprintsDisabled();
        }
    }

    // Returns the parent's type (null without a parent), which the row stores beside parent_id.
    public static async Task<WorkItemTypeId?> ValidateAsync(WriteScope scope, ProposedChange change, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(change.Title))
        {
            throw ApiException.Validation("A work item needs a title.");
        }

        if (change.Priority is < 1 or > 4 || change.Severity is < 1 or > 4 || change.Points is < 0 or > 9999.99m)
        {
            throw ApiException.Validation("Priority and severity run from 1 to 4, and points from 0 to 9999.99.");
        }

        CheckEstimateRange(change.EstimateTokens);
        if (change.FoundBeforeRelease && change.Type != WorkItemTypeId.Bug)
        {
            throw ApiException.Validation("Only a Bug can be marked found before release.", "foundBeforeRelease");
        }

        FeatureFieldRules.Check(change.Type, change.Goal, change.StatusLine, change.StatusVerifiedAt, change.Health);
        FeatureFieldRules.CheckSharedBranch(change.Type, change.SharedBranch);
        FeatureFieldRules.CheckMeasure(change.Type, change.Measure);
        await CheckStateAsync(scope, change, cancellationToken);
        if (change.AssigneeId is { } assignee && !await ExistsAsync(scope, "SELECT EXISTS (SELECT 1 FROM app_user WHERE id = @id)", assignee, change.ProjectId, cancellationToken))
        {
            throw ApiException.NotFound("User not found.");
        }

        if (change.SprintId is not null && WorkItemTypeRules.IsHidden(change.Type))
        {
            throw ApiException.Validation(WorkItemTypeRules.NotInSprintMessage(change.Type), "sprint");
        }

        // FOR KEY SHARE holds the sprint until this write commits, so a sprint delete (FOR UPDATE, SprintStore.DeleteAsync)
        // either waits and then counts this item, or archives first and this check finds no sprint.
        if (change.SprintId is { } sprint
            && !await ExistsAsync(scope, "SELECT EXISTS (SELECT 1 FROM sprint WHERE id = @id AND project_id = @projectId AND archived_at IS NULL FOR KEY SHARE)", sprint, change.ProjectId, cancellationToken))
        {
            throw ApiException.NotFound("Sprint not found.");
        }

        return await CheckParentAsync(scope, change, cancellationToken);
    }

    private static async Task CheckStateAsync(WriteScope scope, ProposedChange change, CancellationToken cancellationToken)
    {
        var type = await scope.Connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT type FROM state WHERE id = @id AND project_id = @projectId AND archived_at IS NULL",
            new { id = change.StateId, projectId = change.ProjectId }, scope.Transaction, cancellationToken: cancellationToken));
        if (type != WorkItemTypes.Db(change.Type))
        {
            throw ApiException.Validation("That state doesn't belong to this type of work item.");
        }
    }

    private static async Task<WorkItemTypeId?> CheckParentAsync(WriteScope scope, ProposedChange change, CancellationToken cancellationToken)
    {
        if (change.ParentId is not { } parentId)
        {
            return null;
        }

        var parent = await scope.Connection.QuerySingleOrDefaultAsync<ParentRow>(new CommandDefinition(
            "SELECT project_id AS projectId, type FROM work_item WHERE id = @id", new { id = parentId }, scope.Transaction, cancellationToken: cancellationToken));
        if (parent is null || parent.ProjectId != change.ProjectId)
        {
            throw ApiException.NotFound("Parent not found.");
        }

        var parentType = WorkItemTypes.Parse(parent.Type);
        if (parentId == change.WorkItemId || !WorkItemTypes.IsAllowedParent(change.Type, parentType))
        {
            throw ApiException.Validation($"A {change.Type} can't have a {parentType} as its parent.");
        }

        if (change.Type == WorkItemTypeId.Feature && await IsAncestorAsync(scope, change.WorkItemId, parentId, cancellationToken))
        {
            throw ApiException.Validation("A Feature can't be placed under one of its own sub-features.");
        }

        return parentType;
    }

    // Whether candidate is above (or is) the item's new parent, which would make the Feature its own ancestor.
    private static Task<bool> IsAncestorAsync(WriteScope scope, Guid candidate, Guid parentId, CancellationToken cancellationToken)
        => scope.Connection.QuerySingleAsync<bool>(new CommandDefinition(
            """
            WITH RECURSIVE above AS (
                SELECT id, parent_id FROM work_item WHERE id = @parentId
                UNION
                SELECT w.id, w.parent_id FROM work_item w JOIN above a ON w.id = a.parent_id
            )
            SELECT EXISTS (SELECT 1 FROM above WHERE id = @candidate)
            """,
            new { parentId, candidate }, scope.Transaction, cancellationToken: cancellationToken));

    private static Task<bool> ExistsAsync(WriteScope scope, string sql, Guid id, Guid projectId, CancellationToken cancellationToken)
        => scope.Connection.QuerySingleAsync<bool>(new CommandDefinition(sql, new { id, projectId }, scope.Transaction, cancellationToken: cancellationToken));

    private sealed record ParentRow(Guid ProjectId, string Type);
}
