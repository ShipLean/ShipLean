using Dapper;
using Npgsql;
using ShipLean.Application.Features.Retros.Theming;
using ShipLean.Contracts;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Retros;
using ShipLean.Contracts.Retros.Decide;
using ShipLean.Contracts.WorkItems;

namespace ShipLean.Application.Features.Retros.People;

// Action items over retro points (K5). The item is made by the work item store (its first Proposed state, no sprint, no parent) and
// linked to its points by join rows; a point whose earlier action item was Removed is taken over by archiving that join row.
// The unique index on live join rows is the guard against two writes racing for one point.
// The points may be of another project than the item: the item then has no theme and no raised sprint, which are the points' project's.
internal sealed class RetroActionWriter(NpgsqlDataSource dataSource, IWorkItemStore store, PickRetroThemer pick, RetroActionDetailReader details, IProjectEvents events)
{
    private const string UniqueViolation = "23505";
    private const string AlreadyDecided = "This point is already decided.";

    public Task<RetroActionDetailDto> CreateActionAsync(RetroActionDraft draft, RetroActor actor, CancellationToken cancellationToken)
    {
        RetroChecks.ActionNew(draft.Action);
        return CreateCoreAsync(draft, cancellationToken);
    }

    public async Task<RetroActionDetailDto> AddPointsAsync(Guid workItemId, RetroActionAddPoints request, RetroActor actor, CancellationToken cancellationToken)
    {
        RetroChecks.ActionAddPoints(request);
        Guid projectId;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            projectId = await ProjectOfAsync(connection, workItemId, cancellationToken);
        }

        return await AddPointsAsync(new RetroActionAddDraft(workItemId, projectId, request.PointIds, null), actor, cancellationToken);
    }

    // One transaction: the action item and the points are locked and read inside it, so what is decided is what is written.
    public async Task<RetroActionDetailDto> AddPointsAsync(RetroActionAddDraft draft, RetroActor actor, CancellationToken cancellationToken)
    {
        RetroChecks.ActionAddPoints(new RetroActionAddPoints(draft.PointIds));
        var workItemId = draft.WorkItemId;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        Guid projectId;
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            try
            {
                projectId = await RowForPointsAsync(connection, transaction, workItemId, draft.FixType, cancellationToken);
                var points = await RetroActionPoint.LoadAsync(connection, transaction, draft.PointsProjectId, draft.PointIds, true, cancellationToken);
                var previous = RetroActionPoint.RequireOpen(points);
                var position = await connection.QuerySingleAsync<int>(
                    new CommandDefinition("SELECT COALESCE(max(position) + 1, 0) FROM retro_action_point WHERE work_item_id = @workItemId", new { workItemId }, transaction, cancellationToken: cancellationToken));
                await LinkPointsAsync(connection, transaction, workItemId, draft.PointIds, previous, position, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (PostgresException exception) when (exception.SqlState == UniqueViolation)
            {
                throw ApiException.Conflict(AlreadyDecided);
            }
        }

        return await PublishedAsync(projectId, draft.PointsProjectId, workItemId, cancellationToken);
    }

    // One transaction too. The theme name is resolved first, on the pick themer's own connection, as MoveThemeAsync does;
    // the theme is then required live inside the transaction.
    public async Task<RetroActionDetailDto> UpdateActionAsync(Guid workItemId, RetroActionPut request, RetroActor actor, CancellationToken cancellationToken)
    {
        RetroChecks.ActionPut(request);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var projectId = await ProjectOfAsync(connection, workItemId, cancellationToken);
        var themeId = await ResolveThemeAsync(projectId, request.ThemeId, request.ThemeName, cancellationToken);
        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            var action = await LiveActionAsync(connection, transaction, workItemId, cancellationToken);
            RequireFixType(request, action);
            if (themeId is { } theme)
            {
                await RetroThemeRows.RequireLiveAsync(connection, transaction, action.ProjectId, theme, cancellationToken);
            }

            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE retro_action SET fix_type = @fixType, theme_id = @themeId WHERE work_item_id = @workItemId",
                new { workItemId, fixType = FixTypeText(request.FixType), themeId },
                transaction,
                cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
        }

        return await PublishedAsync(projectId, projectId, workItemId, cancellationToken);
    }

    // What a new action item is created with, all in its first revision: the tier's priority and tag, and the body's description and criteria.
    private static WorkItemChanges? Changes(RetroFixType fixType, RetroActionBody? body)
    {
        var tier = RetroFixTiers.Changes(fixType);
        return body is null
            ? tier
            : (tier ?? new WorkItemChanges()) with
            {
                Description = new FieldSet<string>(body.Description),
                AcceptanceCriteria = new FieldSet<IReadOnlyList<ChecklistItem>>([.. body.AcceptanceCriteria.Select(text => new ChecklistItem(text, false))]),
            };
    }

    private static async Task<Guid> ProjectOfAsync(NpgsqlConnection connection, Guid workItemId, CancellationToken cancellationToken)
        => await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT project_id FROM work_item WHERE id = @workItemId", new { workItemId }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("No action item with that id was found.");

    private async Task<RetroActionDetailDto> CreateCoreAsync(RetroActionDraft draft, CancellationToken cancellationToken)
    {
        var (projectId, pointsProjectId, request, body) = draft;
        var fixType = request.FixType;
        var pointIds = request.PointIds;
        var sameProject = projectId == pointsProjectId;
        var themeId = sameProject ? request.ThemeId : null;
        var themeName = sameProject ? request.ThemeName : null;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<RetroActionPoint> points;
        IReadOnlyDictionary<Guid, Guid> previous;
        // This transaction only reads, to fail early with a clear error before an item is made. It is not the guard: two requests
        // can both pass it, and what stops the second is the live-link index (insert) or the affected-row count of archiving a Removed link.
        await using (var check = await connection.BeginTransactionAsync(cancellationToken))
        {
            points = await RetroActionPoint.LoadAsync(connection, check, pointsProjectId, pointIds, false, cancellationToken);
            previous = RetroActionPoint.RequireOpen(points);
            if (themeId is { } given)
            {
                await RetroThemeRows.RequireLiveAsync(connection, check, projectId, given, cancellationToken);
            }
        }

        var chosen = await ResolveThemeAsync(projectId, themeId, themeName, cancellationToken);
        var theme = chosen ?? (sameProject ? Commonest(points) : null);
        var outcome = await store.CreateAsync(new WorkItemCreate(projectId, WorkItemTypeId.Action, request.Title.Trim(), null, null, Changes(fixType, body)), WriteOptions.User, cancellationToken);
        var created = outcome.Written ?? throw ApiException.Internal();

        var linked = false;
        try
        {
            await LinkAsync(connection, projectId, pointsProjectId, created.Id, theme, chosen, fixType, points, pointIds, previous, cancellationToken);
            linked = true;
        }
        catch (PostgresException exception) when (exception.SqlState == UniqueViolation)
        {
            throw ApiException.Conflict(AlreadyDecided);
        }
        finally
        {
            // However linking failed, a cancellation too, the item made here has no link, so it is removed rather than left loose.
            if (!linked)
            {
                await store.RemoveAsync(created.Id, created.Revision, CancellationToken.None);
            }
        }

        return await PublishedAsync(projectId, pointsProjectId, created.Id, cancellationToken);
    }

    // One transaction: the action row (point_id stays null, K1), then each point's link, archiving the Removed item's join row first.
    private static async Task LinkAsync(
        NpgsqlConnection connection, Guid projectId, Guid pointsProjectId, Guid workItemId, Guid? themeId, Guid? requiredTheme, RetroFixType? fixType,
        IReadOnlyList<RetroActionPoint> points, IReadOnlyList<Guid> pointIds, IReadOnlyDictionary<Guid, Guid> previous, CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (requiredTheme is { } required)
        {
            await RetroThemeRows.RequireLiveAsync(connection, transaction, projectId, required, cancellationToken);
        }

        // Locks the points, so a Not needed made since the check is seen here as a conflict.
        RetroActionPoint.RequireOpen(await RetroActionPoint.LoadAsync(connection, transaction, pointsProjectId, pointIds, true, cancellationToken));
        // A sprint belongs to the points' project, so an item in another one was raised in none.
        var raisedSprint = projectId == pointsProjectId ? points.Select(point => point.SprintId).FirstOrDefault(sprint => sprint is not null) : null;
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO retro_action (work_item_id, project_id, theme_id, raised_sprint_id, fix_type) VALUES (@workItemId, @projectId, @themeId, @raisedSprint, @fixType)",
            new { workItemId, projectId, themeId, raisedSprint, fixType = FixTypeText(fixType) },
            transaction,
            cancellationToken: cancellationToken));
        await LinkPointsAsync(connection, transaction, workItemId, pointIds, previous, 0, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task LinkPointsAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid workItemId, IReadOnlyList<Guid> pointIds, IReadOnlyDictionary<Guid, Guid> previous, int firstPosition, CancellationToken cancellationToken)
    {
        for (var index = 0; index < pointIds.Count; index++)
        {
            var pointId = pointIds[index];
            if (previous.TryGetValue(pointId, out var earlier))
            {
                var archived = await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE retro_action_point SET archived_at = now() WHERE work_item_id = @earlier AND point_id = @pointId AND archived_at IS NULL",
                    new { earlier, pointId },
                    transaction,
                    cancellationToken: cancellationToken));
                if (archived != 1)
                {
                    throw ApiException.Conflict(AlreadyDecided);
                }
            }

            // An archived row for this very pair (the point was taken over from this item once) comes back to life.
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO retro_action_point (work_item_id, point_id, position) VALUES (@workItemId, @pointId, @position)
                ON CONFLICT (work_item_id, point_id) DO UPDATE SET archived_at = NULL, position = EXCLUDED.position
                """,
                new { workItemId, pointId, position = firstPosition + index },
                transaction,
                cancellationToken: cancellationToken));
        }
    }

    // One event for the item's project and, when the points written are of another, one for that. Each lists only the sprints and
    // work items of its own project's points. Read from the links, not the detail, which leaves out what the viewer can't see.
    private async Task<RetroActionDetailDto> PublishedAsync(Guid itemProjectId, Guid pointsProjectId, Guid workItemId, CancellationToken cancellationToken)
    {
        var detail = await details.LoadAsync(workItemId, cancellationToken);
        IReadOnlyList<RetroActionPoint> linked;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            linked = await RetroActionPoint.LinkedAsync(connection, workItemId, cancellationToken);
        }

        foreach (var projectId in new[] { itemProjectId, pointsProjectId }.Distinct())
        {
            var own = linked.Where(point => point.ProjectId == projectId).ToList();
            var sprints = own.Select(point => point.SprintId).OfType<Guid>().Distinct().ToList();
            var items = own.Select(point => point.WorkItemId).OfType<Guid>().Distinct().ToList();
            await events.PublishAsync(new RetroChanged(projectId, sprints, items));
        }

        return detail;
    }

    // The theme the caller named: by id as given, or by name through the pick themer (a new name makes a theme). Null when none was named.
    private async Task<Guid?> ResolveThemeAsync(Guid projectId, Guid? themeId, string? themeName, CancellationToken cancellationToken)
    {
        if (themeId is not null || string.IsNullOrWhiteSpace(themeName))
        {
            return themeId;
        }

        var picked = await pick.AssignAsync(new RetroThemeRequest(projectId, themeName, null, themeName, true), cancellationToken);
        return picked.ThemeId;
    }

    // The theme most of the points have; on a tie the one met first in the order given.
    private static Guid? Commonest(IReadOnlyList<RetroActionPoint> points)
        => points.Select(point => point.ThemeId).OfType<Guid>().GroupBy(id => id).MaxBy(group => group.Count())?.Key;

    private static void RequireFixType(RetroActionPut request, ActionRow action)
    {
        if (request.FixType is null && action.FixType is not null)
        {
            throw ApiException.Validation("An action item that has a type of fix keeps one.", "fixType");
        }
    }

    private static string? FixTypeText(RetroFixType? fixType) => fixType?.ToString().ToLowerInvariant();

    // For an update: a retro action that is not Removed, with its retro_action row locked.
    private static async Task<ActionRow> LiveActionAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid workItemId, CancellationToken cancellationToken)
    {
        var item = await ItemAsync(connection, transaction, workItemId, cancellationToken);
        if (!item.HasRow || item.StateCategory == "removed")
        {
            throw NotAnAction();
        }

        return new ActionRow(item.ProjectId, await LockRowAsync(connection, transaction, workItemId, cancellationToken));
    }

    // For adding points: an action item made by hand is taken too, and gets its retro_action row here. Returns the item's project.
    private static async Task<Guid> RowForPointsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid workItemId, RetroFixType? fixType, CancellationToken cancellationToken)
    {
        var item = await ItemAsync(connection, transaction, workItemId, cancellationToken);
        if (item.StateCategory == "removed" || (!item.HasRow && item.Type != "action"))
        {
            throw NotAnAction();
        }

        if (!item.HasRow)
        {
            // Two first additions can both get here; the second waits for the first's row and leaves it as it is.
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO retro_action (work_item_id, project_id, fix_type) VALUES (@workItemId, @projectId, @fixType) ON CONFLICT (work_item_id) DO NOTHING",
                new { workItemId, projectId = item.ProjectId, fixType = FixTypeText(fixType) },
                transaction,
                cancellationToken: cancellationToken));
        }

        await LockRowAsync(connection, transaction, workItemId, cancellationToken);
        return item.ProjectId;
    }

    // The work item must exist (not_found). It is locked against a change of state until the write commits.
    private static async Task<ItemRow> ItemAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid workItemId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT w.project_id AS projectId, w.type, st.category AS stateCategory, (ra.work_item_id IS NOT NULL) AS hasRow
            FROM work_item w JOIN state st ON st.id = w.state_id LEFT JOIN retro_action ra ON ra.work_item_id = w.id
            WHERE w.id = @workItemId
            FOR SHARE OF w
            """;
        return await connection.QuerySingleOrDefaultAsync<ItemRow>(new CommandDefinition(sql, new { workItemId }, transaction, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("No action item with that id was found.");
    }

    // The retro_action row is locked too, so two writes of one item queue and the second reads what the first wrote. Returns its fix type.
    private static async Task<string?> LockRowAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid workItemId, CancellationToken cancellationToken)
        => await connection.QuerySingleAsync<string?>(
            new CommandDefinition("SELECT fix_type FROM retro_action WHERE work_item_id = @workItemId FOR UPDATE", new { workItemId }, transaction, cancellationToken: cancellationToken));

    private static ApiException NotAnAction() => ApiException.Validation("That is not an action item raised from a retro.", "workItemId");

    private sealed record ActionRow(Guid ProjectId, string? FixType);

    private sealed record ItemRow(Guid ProjectId, string Type, string StateCategory, bool HasRow);
}
