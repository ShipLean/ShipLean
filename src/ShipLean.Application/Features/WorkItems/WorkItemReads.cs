using System.Text.Json;
using Agoda.IoC.Core;
using Dapper;
using Npgsql;
using ShipLean.Application.Features.WorkItems.Reads.Estimates;
using ShipLean.Application.Identity;
using ShipLean.Application.Markdown;
using ShipLean.Application.Sprints;
using ShipLean.Application.WorkItems;
using ShipLean.Application.WorkItems.History;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.Screens;
using ShipLean.Contracts.WorkItems;
using ShipLean.Contracts.WorkItems.Estimates;
using ShipLean.Core;

namespace ShipLean.Application.Features.WorkItems;

// The work item read model by SQL: WorkItemDto with its refs, rendered markdown, children, links and labels. Callers check
// IProjectAccess first. The store reuses it (inside its transaction) to build the conflict body.
[RegisterPerRequest]
public sealed class WorkItemReads(NpgsqlDataSource dataSource, MarkdownRenderer renderer, TimeProvider time, IWorkItemExtras extras, IViewerZone viewerZone)
{
    // Built here, not injected, because the store builds its own WorkItemReads from the data source alone.
    private readonly TokenEstimates _estimates = new(dataSource);

    public Task<WorkItemDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
        => OneAsync($"{WorkItemRow.Select} WHERE w.id = @id", new { id }, cancellationToken);

    // The key is matched exactly (keys are stored upper case); an unknown key and another project's key are both not found.
    public Task<WorkItemDto> GetByKeyAsync(Guid projectId, string key, CancellationToken cancellationToken = default)
        => OneAsync($"{WorkItemRow.Select} WHERE w.project_id = @projectId AND w.key = @key", new { projectId, key = key.ToUpperInvariant() }, cancellationToken);

    // Backlog order; items in the Removed category are left out.
    public async Task<IReadOnlyList<WorkItemDto>> ListAsync(Guid projectId, WorkItemTypeId? type, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<WorkItemDto> items;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            var rows = await WorkItemQueries.RowsAsync(
                connection,
                null,
                $"""
                {WorkItemRow.Select}
                JOIN state s ON s.id = w.state_id
                WHERE w.project_id = @projectId AND s.category <> 'removed' AND {WorkItemTypeRules.NotHiddenSql} AND (@type::text IS NULL OR w.type = @type)
                ORDER BY w.backlog_order, w.number
                """,
                new { projectId, type = type is { } t ? WorkItemTypes.Db(t) : null },
                cancellationToken);
            // A list names no meeting (they are hidden from lists, so are the links to them); the item's own read has them.
            items = await BuildAsync(connection, null, rows, cancellationToken, withMeetingLinks: false);
        }

        return await extras.ApplyListAsync(await WithEstimatesAsync(items, null, null, cancellationToken), cancellationToken);
    }

    // The 409 body for a stale expectedRevision, read inside the writer's transaction.
    public async Task<ConflictDto> ConflictAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, int expectedRevision, CancellationToken cancellationToken)
        => (await ConflictsAsync(connection, transaction, [(id, expectedRevision)], cancellationToken)).Single();

    // The bodies for several stale writes at once, in the order asked for, with one read of their estimates. Everything is read
    // on the writer's connection: a second one could leave the pool with none while this one is held.
    public async Task<IReadOnlyList<ConflictDto>> ConflictsAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, IReadOnlyList<(Guid Id, int ExpectedRevision)> stale, CancellationToken cancellationToken)
    {
        if (stale.Count == 0)
        {
            return [];
        }

        var rows = await WorkItemQueries.RowsAsync(
            connection, transaction, $"{WorkItemRow.Select} WHERE w.id = ANY(@ids)", new { ids = stale.Select(s => s.Id).ToArray() }, cancellationToken);
        var items = (await WithEstimatesAsync(await BuildAsync(connection, transaction, rows, cancellationToken), connection, transaction, cancellationToken)).ToDictionary(i => i.Id);
        var conflicts = new List<ConflictDto>(stale.Count);
        foreach (var (id, expectedRevision) in stale)
        {
            var theirs = (await WorkItemQueries.RevisionRowsAsync(connection, transaction, id, cancellationToken)).Where(r => r.Rev > expectedRevision).Reverse().ToList();
            var users = await UsersAsync(connection, transaction, [.. theirs.Select(r => r.ChangedBy).OfType<Guid>().Distinct()], cancellationToken);
            var dtos = theirs.Select(r => new RevisionDto(
                r.Rev,
                r.ChangedBy is { } by ? users.GetValueOrDefault(by) : null,
                r.ChangedAt,
                DisplayDate.Relative(r.ChangedAt, time.GetUtcNow(), viewerZone.Zone),
                r.Origin,
                [.. r.Changes.Select(EstimateHistoryLabels.Labelled)],
                r.AgentName,
                r.Webhook)).ToList();
            conflicts.Add(new ConflictDto("This work item was changed by someone else.", ApiErrorCodes.Conflict, items[id], dtos));
        }

        return conflicts;
    }

    // In a token project the item and its children carry tokens and no points (C3); in a points project nothing changes.
    public static WorkItemDto WithEstimates(WorkItemDto item, IReadOnlyDictionary<Guid, TokenEstimateDto> estimates) => item with
    {
        Points = null,
        Tokens = estimates[item.Id],
        Children = [.. item.Children.Select(c => c with { Points = null, Tokens = estimates[c.Id] })],
    };

    private async Task<WorkItemDto> OneAsync(string sql, object parameters, CancellationToken cancellationToken)
    {
        WorkItemDto item;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            var rows = await WorkItemQueries.RowsAsync(connection, null, sql, parameters, cancellationToken);
            item = (await BuildAsync(connection, null, rows, cancellationToken)).SingleOrDefault() ?? throw ApiException.NotFound("Work item not found.");
        }

        return await extras.ApplyAsync((await WithEstimatesAsync([item], null, null, cancellationToken))[0], cancellationToken);
    }

    // One estimates read per project, for the items and their children together. connection is the one the caller holds, or
    // null when it holds none.
    private async Task<IReadOnlyList<WorkItemDto>> WithEstimatesAsync(
        IReadOnlyList<WorkItemDto> items, NpgsqlConnection? connection, NpgsqlTransaction? transaction, CancellationToken cancellationToken)
    {
        var result = items.ToDictionary(i => i.Id);
        foreach (var project in items.GroupBy(i => i.ProjectId))
        {
            var ids = project.SelectMany(i => i.Children.Select(c => c.Id).Prepend(i.Id)).ToList();
            var read = connection is null
                ? _estimates.ForAsync(project.Key, ids, cancellationToken)
                : _estimates.ForAsync(connection, transaction, project.Key, ids, cancellationToken);
            if (await read is { } estimates)
            {
                foreach (var item in project)
                {
                    result[item.Id] = WithEstimates(item, estimates);
                }
            }
        }

        return [.. items.Select(i => result[i.Id])];
    }

    private async Task<IReadOnlyList<WorkItemDto>> BuildAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, IReadOnlyList<WorkItemRow> rows, CancellationToken cancellationToken, bool withMeetingLinks = true)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var ids = rows.Select(r => r.Id).ToArray();
        var children = (await connection.QueryAsync<ChildRow>(new CommandDefinition(
            """
            SELECT c.parent_id AS parentId, c.id, c.key, c.type, c.title, c.state_id AS stateId, c.assigned_to AS assigneeId, c.story_points AS points, c.sprint_id AS sprintId
            FROM work_item c
            WHERE c.parent_id = ANY(@ids)
            ORDER BY c.backlog_order, c.number
            """,
            new { ids }, transaction, cancellationToken: cancellationToken))).ToList();
        var links = await WorkItemQueries.LinkRowsAsync(connection, transaction, ids, cancellationToken);
        if (!withMeetingLinks)
        {
            links = [.. links.Where(l => l.MeetingStartedAt is null)];
        }

        // The live image attachments the descriptions' images are matched against, oldest first (the newest of a name wins).
        var images = (await connection.QueryAsync<AttachmentRow>(new CommandDefinition(
            $"""
            SELECT a.id, a.work_item_id AS workItemId, a.name, a.content_type AS contentType, a.size_bytes AS sizeBytes, a.created_at AS createdAt,
                   u.id AS uploaderId, u.name AS uploaderName, u.initials AS uploaderInitials, u.avatar_colour AS uploaderColour, {UserRefs.PhotoUrlSql} AS uploaderPhotoUrl,
                   a.agent_name AS agentName, a.uploaded_via AS uploadedVia,
                   (SELECT count(*)::int FROM attachment r WHERE r.work_item_id = a.work_item_id AND r.name = a.name AND r.archived_at IS NOT NULL) AS replacedCount
            FROM attachment a LEFT JOIN app_user u ON u.id = a.uploaded_by
            WHERE a.work_item_id = ANY(@ids) AND a.archived_at IS NULL
            ORDER BY a.created_at, a.id
            """,
            new { ids }, transaction, cancellationToken: cancellationToken)))
            .Select(a => a.ToDto(time.GetUtcNow(), viewerZone.Zone)).Where(a => a.Kind == AttachmentKind.Image).ToList();
        var users = await UsersAsync(
            connection, transaction,
            [.. rows.SelectMany(r => new[] { r.AssigneeId, r.CreatedBy, r.ChangedBy, r.StatusVerifiedBy, r.HealthSetBy }).Concat(children.Select(c => c.AssigneeId)).OfType<Guid>().Distinct()],
            cancellationToken);
        var states = (await connection.QueryAsync<StateRow>(new CommandDefinition(
            "SELECT id, name, category FROM state WHERE id = ANY(@ids)",
            new { ids = rows.Select(r => r.StateId).Concat(children.Select(c => c.StateId)).Distinct().ToArray() }, transaction, cancellationToken: cancellationToken)))
            .ToDictionary(s => s.Id, s => new StateRef(s.Id, s.Name, Enum.Parse<StateCategory>(s.Category, ignoreCase: true)));
        var today = SprintLabels.Today(time);
        var sprints = (await connection.QueryAsync<SprintRow>(new CommandDefinition(
            "SELECT id, name, to_char(start_date, 'YYYY-MM-DD') AS startDate, to_char(end_date, 'YYYY-MM-DD') AS endDate FROM sprint WHERE id = ANY(@ids)",
            new { ids = rows.Select(r => r.SprintId).Concat(children.Select(c => c.SprintId)).OfType<Guid>().Distinct().ToArray() }, transaction, cancellationToken: cancellationToken)))
            .ToDictionary(s => s.Id, s => s.ToRef(today));
        var parents = (await connection.QueryAsync<ParentRow>(new CommandDefinition(
            "SELECT id, key, type, title FROM work_item WHERE id = ANY(@ids)",
            new { ids = rows.Select(r => r.ParentId).OfType<Guid>().Distinct().ToArray() }, transaction, cancellationToken: cancellationToken)))
            .ToDictionary(p => p.Id, p => new ParentRefDto(p.Id, p.Key, WorkItemTypes.Ref(WorkItemTypes.Parse(p.Type)), p.Title));

        return [.. rows.Select(row => ToDto(row, users, states, sprints, parents, children, links, images))];
    }

    private WorkItemDto ToDto(
        WorkItemRow row,
        IReadOnlyDictionary<Guid, UserRef> users,
        IReadOnlyDictionary<Guid, StateRef> states,
        IReadOnlyDictionary<Guid, SprintRef> sprints,
        IReadOnlyDictionary<Guid, ParentRefDto> parents,
        IReadOnlyList<ChildRow> children,
        IReadOnlyList<WorkItemLinkRow> links,
        IReadOnlyList<AttachmentDto> images)
    {
        var itemImages = new MarkdownImageContext([.. images.Where(a => a.WorkItemId == row.Id)]);
        var description = renderer.Render(row.Description, itemImages);
        var repro = renderer.Render(row.ReproSteps, itemImages);
        return new WorkItemDto(
            row.Id,
            row.ProjectId,
            row.Key,
            row.Number,
            WorkItemTypes.Ref(WorkItemTypes.Parse(row.Type)),
            row.Title,
            description.Markdown,
            description.Html,
            row.Criteria,
            repro.Markdown,
            repro.Html,
            row.Severity,
            row.FoundBeforeRelease,
            states[row.StateId],
            Lookup(users, row.AssigneeId),
            Lookup(users, row.CreatedBy),
            Lookup(users, row.ChangedBy),
            row.SprintId is { } sprint ? sprints[sprint] : null,
            row.Priority,
            WorkItemPoints.Normalise(row.Points),
            row.ParentId is { } parent ? parents[parent] : null,
            row.Tags,
            new BoardPositionDto(row.ColumnId, row.ColumnDone, row.LaneId, row.ColumnOrder),
            row.BacklogOrder,
            [.. links.Where(l => !l.Incoming && l.SourceId == row.Id).Select(l => l.ToDto(time.GetUtcNow(), viewerZone.Zone))],
            [.. links.Where(l => l.Incoming && l.SourceId == row.Id).Select(l => new CausedRefDto(l.TargetId!.Value, l.TargetKey!, l.TargetTitle!))],
            [.. children.Where(c => c.ParentId == row.Id).Select(c => new ChildSummaryDto(
                c.Id, c.Key, WorkItemTypes.Ref(WorkItemTypes.Parse(c.Type)), c.Title, states[c.StateId], Lookup(users, c.AssigneeId), WorkItemPoints.Normalise(c.Points),
                c.SprintId is { } childSprint ? sprints[childSprint] : null))],
            row.Original,
            row.Revision,
            row.CreatedAt,
            DisplayDate.Relative(row.CreatedAt, time.GetUtcNow(), viewerZone.Zone),
            row.ChangedAt,
            DisplayDate.Relative(row.ChangedAt, time.GetUtcNow(), viewerZone.Zone),
            row.Goal,
            row.StatusLine,
            row.StatusVerifiedAt is { } verified
                ? new StatusVerifiedDto(
                    verified, DisplayDate.Relative(verified, time.GetUtcNow(), viewerZone.Zone), StatusVerifiedDto.IsStale(verified, time.GetUtcNow()),
                    Lookup(users, row.StatusVerifiedBy), row.StatusVerifiedAgent, row.StatusVerifiedVia)
                : null,
            row.Slug,
            row.StartedOn,
            row.StartedOn is { } started ? DisplayDate.ShortDay(DisplayDate.StartOfDay(started, viewerZone.Zone), time.GetUtcNow(), viewerZone.Zone) : null,
            row.HealthValue,
            row.HealthSetAt is { } healthSet ? new HealthSetDto(healthSet, DisplayDate.Relative(healthSet, time.GetUtcNow(), viewerZone.Zone), Lookup(users, row.HealthSetBy), row.HealthSetAgent) : null,
            FeatureMeasureView.Of(row.Measure, time.GetUtcNow(), viewerZone.Zone),
            // TODO: roll up the children's counts and count open asks for NeedsYou.
            [],
            null,
            // TODO: true when Inspection is on for the instance and the project.
            false);
    }

    private static UserRef? Lookup(IReadOnlyDictionary<Guid, UserRef> users, Guid? id) => id is { } value ? users.GetValueOrDefault(value) : null;

    private static async Task<IReadOnlyDictionary<Guid, UserRef>> UsersAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid[] ids, CancellationToken cancellationToken)
        => (await connection.QueryAsync<UserRef>(new CommandDefinition(
            $"SELECT {UserRefs.Columns} FROM app_user u WHERE u.id = ANY(@ids)", new { ids }, transaction, cancellationToken: cancellationToken)))
            .ToDictionary(u => u.Id);

    private sealed record ChildRow(Guid ParentId, Guid Id, string Key, string Type, string Title, Guid StateId, Guid? AssigneeId, decimal? Points, Guid? SprintId);

    // An attachment as the image matching reads it; its kind comes from AttachmentKinds.Of.
    private sealed record AttachmentRow(
        Guid Id,
        Guid WorkItemId,
        string Name,
        string ContentType,
        long SizeBytes,
        DateTimeOffset CreatedAt,
        Guid? UploaderId,
        string? UploaderName,
        string? UploaderInitials,
        string? UploaderColour,
        string? UploaderPhotoUrl,
        string? AgentName,
        string? UploadedVia,
        int ReplacedCount)
    {
        public AttachmentDto ToDto(DateTimeOffset now, TimeZoneInfo zone)
            => new(
                Id, WorkItemId, Name, ContentType, SizeBytes,
                UploaderId is { } id ? new UserRef(id, UploaderName!, UploaderInitials!, UploaderColour!, UploaderPhotoUrl) : null,
                CreatedAt, DisplayDate.Relative(CreatedAt, now, zone), $"/api/attachments/{Id}/content", AttachmentKinds.Of(Name, ContentType), ReplacedCount, AgentName, UploadedVia);
    }

    private sealed record StateRow(Guid Id, string Name, string Category);

    private sealed record ParentRow(Guid Id, string Key, string Type, string Title);

    private sealed record SprintRow(Guid Id, string Name, string StartDate, string EndDate)
    {
        public SprintRef ToRef(DateOnly today)
        {
            var start = DateOnly.ParseExact(StartDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            var end = DateOnly.ParseExact(EndDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            return new SprintRef(Id, Name, SprintLabels.Phase(start, end, today).ToStatus());
        }
    }
}
