using System.Text.Json;
using Dapper;
using Npgsql;
using ShipLean.Application.Database;
using ShipLean.Application.Plans;
using ShipLean.Contracts.Links;
using ShipLean.Contracts.Persisted;
using ShipLean.Contracts.Refs;
using ShipLean.Contracts.WorkItems;
using ShipLean.Core;

namespace ShipLean.Application.Features.Links.Rows;

// Reads and writes work_item_link rows for the link endpoints, the card service, the refresh and the reported state. Plain
// storage: no access check, no validation, no events (the caller does those). Nothing is hard-deleted: Archive sets archived_at,
// and every read skips archived rows. A write to an unknown or archived link changes nothing and answers false.
public sealed class LinkCardRows(NpgsqlDataSource dataSource)
{
    private sealed record ArchivedRow(Guid WorkItemId, Guid? TargetId, Guid ProjectId);

    private sealed record WorkItemLinkQueryRow(Guid Id, string TypeText, Guid WorkItemId, string Key, string Title, string ItemType, Guid StateId, string StateName, string StateCategory, DateTimeOffset? MeetingStartedAt, string? MeetingSummary);

    // The item's live URL links, oldest first.
    public async Task<IReadOnlyList<LinkCardRow>> ListAsync(Guid workItemId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return [.. await connection.QueryAsync<LinkCardRow>(new CommandDefinition(
            $"SELECT {LinkCardRow.Columns} {LinkCardRow.From} WHERE l.source_id = @workItemId AND l.link_type = 'url' AND l.archived_at IS NULL ORDER BY l.created_at, l.id",
            new { workItemId }, cancellationToken: cancellationToken))];
    }

    // The item's live links to other work items, oldest first: the links it made, and the Related links a meeting and an item share
    // that the other end made, so both ends list each other whichever way the link was made (the rule WorkItemDto.Links follows, in
    // WorkItemLinkRow.Select). A link to or from a meeting lists only when the meeting is in the item's project, is not removed and
    // the project has Meetings on. A reverse row carries the other end's own id, key, title, type and state, and the link's id.
    public async Task<IReadOnlyList<WorkItemLinkRowDto>> ListWorkItemLinksAsync(Guid workItemId, CancellationToken cancellationToken, TimeZoneInfo? zone = null)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<WorkItemLinkQueryRow>(new CommandDefinition(
            $"""
            SELECT x.id, x.typeText, x.workItemId, x.key, x.title, x.itemType, x.stateId, x.stateName, x.stateCategory, x.meetingStartedAt, x.meetingSummary
            FROM (
                SELECT l.id, l.link_type AS typeText, t.id AS workItemId, t.key, t.title, t.type AS itemType,
                       s.id AS stateId, s.name AS stateName, s.category AS stateCategory, mt.started_at AS meetingStartedAt, mt.summary AS meetingSummary, l.created_at AS createdAt
                FROM work_item_link l
                JOIN work_item a ON a.id = l.source_id
                JOIN project ap ON ap.id = a.project_id
                JOIN work_item t ON t.id = l.target_id
                LEFT JOIN meeting mt ON mt.work_item_id = t.id
                JOIN state s ON s.id = t.state_id
                WHERE l.source_id = @workItemId AND l.link_type <> 'url' AND l.archived_at IS NULL
                  AND (t.type <> 'meeting' OR (t.project_id = a.project_id AND s.category <> 'removed' AND ap.meetings_enabled))
                UNION ALL
                SELECT l.id, l.link_type, o.id, o.key, o.title, o.type, s.id, s.name, s.category, mo.started_at, mo.summary, l.created_at
                FROM work_item_link l
                JOIN work_item o ON o.id = l.source_id
                LEFT JOIN meeting mo ON mo.work_item_id = o.id
                JOIN state s ON s.id = o.state_id
                JOIN work_item a ON a.id = l.target_id
                JOIN project ap ON ap.id = a.project_id
                WHERE l.target_id = @workItemId AND l.link_type = 'related' AND l.archived_at IS NULL
                  AND (o.type = 'meeting' OR a.type = 'meeting')
                  AND (o.type <> 'meeting' OR (o.project_id = a.project_id AND s.category <> 'removed' AND ap.meetings_enabled))
            ) x
            ORDER BY x.createdAt, x.id
            """,
            new { workItemId }, cancellationToken: cancellationToken));
        return [.. rows.Select(r => ToDto(r, zone ?? TimeZoneInfo.Utc))];
    }

    // One live link to another work item, as the work item list shows it. Null when it is archived, unknown or a URL link.
    public async Task<WorkItemLinkRowDto?> FindWorkItemLinkAsync(Guid id, CancellationToken cancellationToken, TimeZoneInfo? zone = null)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<WorkItemLinkQueryRow>(new CommandDefinition(
            $"{WorkItemLinkSelect} WHERE l.id = @id AND l.link_type <> 'url' AND l.archived_at IS NULL", new { id }, cancellationToken: cancellationToken));
        return row is null ? null : ToDto(row, zone ?? TimeZoneInfo.Utc);
    }

    // One live URL link. Null when it is archived, unknown or a link to a work item.
    public async Task<LinkCardRow?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<LinkCardRow>(new CommandDefinition(
            $"SELECT {LinkCardRow.Columns} {LinkCardRow.From} WHERE l.id = @id AND l.link_type = 'url' AND l.archived_at IS NULL", new { id }, cancellationToken: cancellationToken));
    }

    // Every live URL link with exactly this address, on any work item of a project the user is a live member of.
    public async Task<IReadOnlyList<LinkCardRow>> FindByUrlAsync(string url, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return [.. await connection.QueryAsync<LinkCardRow>(new CommandDefinition(
            $"""
            SELECT {LinkCardRow.Columns} {LinkCardRow.From}
            JOIN project_member m ON m.project_id = w.project_id AND m.user_id = @userId AND m.archived_at IS NULL
            WHERE l.url = @url AND l.link_type = 'url' AND l.archived_at IS NULL
            ORDER BY l.created_at, l.id
            """,
            new { url, userId }, cancellationToken: cancellationToken))];
    }

    // A blank title or note is stored as null. Returns the new row's id.
    public async Task<Guid> InsertUrlAsync(
        Guid workItemId, string url, string? title, string? note, LinkKind kind, Guid? createdBy, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var id = Guid.NewGuid();
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO work_item_link (id, source_id, link_type, url, title, note, kind, created_by, created_at)
            VALUES (@id, @workItemId, 'url', @url, @title, @note, @kind, @createdBy, @createdAt)
            """,
            new { id, workItemId, url, title = NullIfBlank(title), note = NullIfBlank(note), kind = LinkCardRow.ToDb(kind), createdBy, createdAt }, cancellationToken: cancellationToken));
        return id;
    }

    // Inserts the link unless it is already there, and returns the new row's id, or null when it is. Already there: a live link of this
    // type from source to target, or (for Related, with a meeting at either end) from target to source. The check and the insert run in
    // one transaction under the pair's advisory lock, so two adds in opposite directions cannot both insert. The database refuses a link
    // to the item itself and a Url type; the caller checks first.
    public async Task<Guid?> InsertWorkItemLinkAsync(Guid sourceId, Guid targetId, LinkType type, Guid? createdBy, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await LinkPairLock.AcquireAsync(connection, transaction, sourceId, targetId, cancellationToken);
        var typeText = LinkCardRow.ToDb(type);
        var exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            """
            SELECT EXISTS (
                SELECT 1 FROM work_item_link
                WHERE link_type = @type AND archived_at IS NULL
                  AND ((source_id = @sourceId AND target_id = @targetId)
                       OR (@type = 'related' AND source_id = @targetId AND target_id = @sourceId
                           AND EXISTS (SELECT 1 FROM meeting WHERE work_item_id IN (@sourceId, @targetId)))))
            """,
            new { sourceId, targetId, type = typeText }, transaction, cancellationToken: cancellationToken));
        if (exists)
        {
            return null;
        }

        var id = Guid.NewGuid();
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO work_item_link (id, source_id, target_id, link_type, created_by, created_at)
            VALUES (@id, @sourceId, @targetId, @type, @createdBy, @createdAt)
            """,
            new { id, sourceId, targetId, type = typeText, createdBy, createdAt }, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return id;
    }

    // Replaces everything the preview holds (null clears a field). Does not touch the typed title, note or state.
    public async Task<bool> UpdatePreviewAsync(Guid id, LinkPreviewWrite preview, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE work_item_link
            SET preview_title = @title, preview_description = @description, preview_site = @site, preview_image_key = @imageKey,
                preview_favicon_key = @faviconKey, preview_status = @status, preview_fetched_at = @fetchedAt,
                number = @number, location = @location, author = @author
            WHERE id = @id AND link_type = 'url' AND archived_at IS NULL
            """,
            new
            {
                id, title = preview.Title, description = preview.Description, site = preview.Site, imageKey = preview.ImageKey, faviconKey = preview.FaviconKey,
                status = LinkCardRow.ToDb(preview.Status), fetchedAt = preview.FetchedAt, number = preview.Number, location = preview.Location, author = preview.Author,
            }, cancellationToken: cancellationToken)) > 0;
    }

    // Replaces the state, where it came from, when it was true and who reported it.
    public async Task<bool> UpdateStateAsync(Guid id, LinkStateWrite state, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE work_item_link
            SET state = @state, state_source = @source, state_as_of = @asOf, state_reported_by = @reportedBy
            WHERE id = @id AND link_type = 'url' AND archived_at IS NULL
            """,
            new { id, state = state.State is { } s ? LinkCardRow.ToDb(s) : null, source = LinkCardRow.ToDb(state.Source), asOf = state.AsOf, reportedBy = state.ReportedBy },
            cancellationToken: cancellationToken)) > 0;
    }

    // Writes both the typed title and the note as given; blank is stored as null.
    public async Task<bool> UpdateTextAsync(Guid id, string? title, string? note, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE work_item_link SET title = @title, note = @note WHERE id = @id AND link_type = 'url' AND archived_at IS NULL",
            new { id, title = NullIfBlank(title), note = NullIfBlank(note) }, cancellationToken: cancellationToken)) > 0;
    }

    // Sets committed_at on the live commit-titled url link with this address, only while it is null. True when a row was set.
    public async Task<bool> SetCommitTimeAsync(Guid workItemId, string url, DateTimeOffset committedAt, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE work_item_link SET committed_at = @committedAt WHERE source_id = @workItemId AND link_type = 'url' AND url = @url AND archived_at IS NULL AND committed_at IS NULL AND starts_with(title, @prefix)",
            new { workItemId, url, committedAt, prefix = PlanMarkers.CommitPrefix }, cancellationToken: cancellationToken)) > 0;
    }

    // Hides a URL link or a link to a work item. Returns the work item it was on, the other end for a link to a work item (null for a URL link),
    // and the project, or null when it was unknown or already archived.
    public async Task<(Guid WorkItemId, Guid? TargetId, Guid ProjectId)?> ArchiveAsync(Guid id, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<ArchivedRow>(new CommandDefinition(
            """
            UPDATE work_item_link l SET archived_at = @at
            FROM work_item w
            WHERE l.id = @id AND l.archived_at IS NULL AND w.id = l.source_id
            RETURNING l.source_id AS WorkItemId, l.target_id AS TargetId, w.project_id AS ProjectId
            """,
            new { id, at }, cancellationToken: cancellationToken));
        return row is null ? null : (row.WorkItemId, row.TargetId, row.ProjectId);
    }

    // The project of a work item, or null for an unknown one.
    public async Task<Guid?> ProjectOfAsync(Guid workItemId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT project_id FROM work_item WHERE id = @workItemId", new { workItemId }, cancellationToken: cancellationToken));
    }

    // The id of the work item with this key in the project, or null. Keys are upper case (SHIP-142); the lookup ignores case.
    public async Task<Guid?> FindWorkItemByKeyAsync(Guid projectId, string key, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT id FROM work_item WHERE project_id = @projectId AND key = upper(@key)", new { projectId, key = key.Trim() }, cancellationToken: cancellationToken));
    }

    private const string WorkItemLinkSelect =
        """
        SELECT l.id, l.link_type AS typeText, t.id AS workItemId, t.key, t.title, t.type AS itemType,
               s.id AS stateId, s.name AS stateName, s.category AS stateCategory,
               mt.started_at AS meetingStartedAt, mt.summary AS meetingSummary
        FROM work_item_link l
        JOIN work_item t ON t.id = l.target_id
        LEFT JOIN meeting mt ON mt.work_item_id = t.id
        JOIN state s ON s.id = t.state_id
        """;

    // The types of these items, for a rule that depends on both ends of a link.
    public async Task<IReadOnlyDictionary<Guid, WorkItemTypeId>> TypesOfAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<(Guid Id, string Type)>(new CommandDefinition(
            "SELECT id, type FROM work_item WHERE id = ANY(@ids)", new { ids }, cancellationToken: cancellationToken));
        return rows.ToDictionary(r => r.Id, r => Enum.Parse<WorkItemTypeId>(r.Type, ignoreCase: true));
    }

    private static WorkItemLinkRowDto ToDto(WorkItemLinkQueryRow row, TimeZoneInfo zone)
    {
        var type = Enum.Parse<WorkItemTypeId>(row.ItemType, ignoreCase: true);
        return new WorkItemLinkRowDto(
            row.Id, Enum.Parse<LinkType>(row.TypeText, ignoreCase: true), row.WorkItemId, row.Key, row.Title,
            new TypeRef(type, WorkItemTypeRules.Name(type)),
            new StateRef(row.StateId, row.StateName, Enum.Parse<StateCategory>(row.StateCategory, ignoreCase: true)),
            row.MeetingStartedAt is { } startedAt ? new LinkMeetingDto(startedAt, DisplayDate.DayTime(startedAt, zone), row.MeetingSummary) : null);
    }

    private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
