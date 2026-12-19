using ShipLean.Application.Images;
using ShipLean.Application.Storage;
using System.Data.Common;
using Dapper;
using Microsoft.Net.Http.Headers;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;

namespace ShipLean.Application.Features.WorkItemDetails.Attachments;

// IAttachmentStore over Postgres rows and IBlobStore bytes. Both uploads and imports count bytes while streaming into the
// blob store and refuse a file over AttachmentLimits (nothing is kept). Archiving sets archived_at; the row and its blob stay, except a video's blob, which ArchivedVideoSweeper deletes later.
// Uploading a name already on the item archives the old row (the new one counts it in ReplacedCount); the item holds at most
// AttachmentLimits.MaxItemBytes live (both checked under a lock on the item row, so concurrent uploads cannot overshoot either), and an SVG is stored sanitised and marked so. A re-run import writes a new blob and swaps the row to it after the put succeeds. Add and archive publish
// attachmentsChanged after the write; an import publishes nothing (it reports through importProgress).
public sealed class AttachmentStore(
    NpgsqlDataSource dataSource,
    ICurrentUser currentUser,
    IBlobStore blobs,
    TimeProvider clock,
    IProjectEvents events,
    AttachmentLimits limits,
    IViewerZone viewerZone) : IAttachmentStore
{
    private const string FallbackContentType = "application/octet-stream";

    private const string BinaryOctetStream = "binary/octet-stream";

    private const string SvgContentType = "image/svg+xml";

    private const string RunLogNameReserved = "That name is reserved for an agent run log.";

    private static readonly string SelectLive = $"SELECT {AttachmentRow.Columns} {AttachmentRow.From} WHERE a.id = @id AND a.archived_at IS NULL";

    public async Task<IReadOnlyList<AttachmentDto>> ListAsync(Guid workItemId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await RequireWorkItemAsync(connection, workItemId, cancellationToken);
        var rows = await connection.QueryAsync<AttachmentRow>(new CommandDefinition(
            $"SELECT {AttachmentRow.Columns} {AttachmentRow.From} WHERE a.work_item_id = @workItemId AND a.archived_at IS NULL ORDER BY a.created_at, a.id",
            new { workItemId }, cancellationToken: cancellationToken));
        return [.. rows.Select(r => r.ToDto(clock.GetUtcNow(), viewerZone.Zone))];
    }

    public async Task<AttachmentDto> AddAsync(Guid workItemId, string name, string contentType, Stream content, AttachmentSource? source = null, CancellationToken cancellationToken = default, bool? screenMockup = null, bool? design = null)
    {
        var cleanName = RequireName(name);
        var type = StoredContentType(contentType, cleanName);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await RequireWorkItemAsync(connection, workItemId, cancellationToken);
        var id = Guid.NewGuid();
        var storageRef = NewRef();
        var (size, storedType, sanitized) = await PutAsync(storageRef, content, cleanName, type, limits.MaxBytes, cancellationToken);
        type = storedType;
        var searchText = await SearchTextAsync(storageRef, cleanName, type, size, cancellationToken);
        var row = new NewAttachment(id, workItemId, cleanName, type, size, storageRef, sanitized, searchText, source, screenMockup, design);
        (AttachmentRow Row, int? DesignVersion) added;
        try
        {
            added = await StoreAsync(connection, row, cancellationToken);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // The item lock should leave no second live row to collide with; if one slipped through, it is replaced like any other.
            added = await StoreAsync(connection, row, cancellationToken);
        }

        await PublishChangedAsync(connection, workItemId, cancellationToken);
        await PublishVersionsAsync(connection, workItemId, added.DesignVersion is { } version ? [(added.Row.Name, version)] : [], cancellationToken);
        return added.Row.ToDto(clock.GetUtcNow(), viewerZone.Zone);
    }

    public async Task<(AttachmentDto Attachment, BlobContent Content)> OpenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var (attachment, content, _) = await OpenServedAsync(id, cancellationToken);
        return (attachment, content);
    }

    // OpenAsync plus whether a browser may show the file in place (AttachmentServing). The caller disposes the content.
    public async Task<(AttachmentDto Attachment, BlobContent Content, bool Inline)> OpenServedAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<AttachmentRow>(new CommandDefinition(SelectLive, new { id }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("That attachment does not exist.");
        if (AttachmentServing.IsPlayable(row.ContentType))
        {
            // Decided here, before a header is written: a stream that opens lazily would otherwise fail halfway through the response.
            if (!await blobs.ExistsAsync(row.StorageRef, cancellationToken))
            {
                throw ApiException.NotFound("That attachment does not exist.");
            }

            return (row.ToDto(clock.GetUtcNow(), viewerZone.Zone), new BlobContent(new BlobRangeStream(blobs, row.StorageRef, row.SizeBytes), row.ContentType), false);
        }

        var blob = await blobs.GetAsync(row.StorageRef, cancellationToken) ?? throw ApiException.NotFound("That attachment does not exist.");
        return (row.ToDto(clock.GetUtcNow(), viewerZone.Zone), new BlobContent(blob.Content, row.ContentType), AttachmentServing.IsInline(row.ContentType, row.Sanitized));
    }

    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var workItemId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            "UPDATE attachment SET archived_at = @now WHERE id = @id AND archived_at IS NULL RETURNING work_item_id",
            new { id, now = clock.GetUtcNow() }, cancellationToken: cancellationToken));
        if (workItemId is null)
        {
            throw ApiException.NotFound("That attachment does not exist.");
        }

        await PublishChangedAsync(connection, workItemId.Value, cancellationToken);
    }

    public async Task<Guid> ImportAsync(Guid workItemId, ImportedAttachment attachment, Stream content, CancellationToken cancellationToken = default)
    {
        var cleanName = RequireName(attachment.Name);
        var type = StoredContentType(attachment.ContentType, cleanName);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await RequireWorkItemAsync(connection, workItemId, cancellationToken);
        if (attachment.UploadedById is { } uploader
            && !await connection.ExecuteScalarAsync<bool>(new CommandDefinition("SELECT EXISTS (SELECT 1 FROM app_user WHERE id = @uploader)", new { uploader }, cancellationToken: cancellationToken)))
        {
            throw ApiException.NotFound("That user does not exist.");
        }

        var storageRef = NewRef();
        var (size, storedType, sanitized) = await PutAsync(storageRef, content, cleanName, type, limits.MaxBytes, cancellationToken);
        type = storedType;
        // Under the item lock, like an upload: another live file of the same name is archived (as a replace would), so the live-name index holds.
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT id FROM work_item WHERE id = @workItemId FOR NO KEY UPDATE", new { workItemId }, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE attachment SET archived_at = @now
            WHERE work_item_id = @workItemId AND name = @name AND archived_at IS NULL
              AND (original_system, original_system_id) IS DISTINCT FROM (@system, @systemId)
            """,
            new { workItemId, name = cleanName, now = clock.GetUtcNow(), system = attachment.OriginalSystem, systemId = attachment.OriginalSystemId },
            transaction, cancellationToken: cancellationToken));
        var id = await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
            """
            INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, original_system, original_system_id, created_at, sanitized)
            VALUES (@id, @workItemId, @name, @type, @size, @storageRef, @uploader, @system, @systemId, @createdAt, @sanitized)
            ON CONFLICT (work_item_id, original_system, original_system_id) WHERE original_system IS NOT NULL
            DO UPDATE SET name = excluded.name, content_type = excluded.content_type, size_bytes = excluded.size_bytes, storage_ref = excluded.storage_ref, sanitized = excluded.sanitized
            RETURNING id
            """,
            new
            {
                id = Guid.NewGuid(), workItemId, name = cleanName, type, size, storageRef, uploader = attachment.UploadedById,
                system = attachment.OriginalSystem, systemId = attachment.OriginalSystemId, createdAt = attachment.CreatedAt, sanitized,
            },
            transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return id;
    }

    public async Task<StagedAttachment> StageAsync(Guid workItemId, string name, string contentType, Stream content, AttachmentSource? source = null, long? maxBytes = null, CancellationToken cancellationToken = default, bool? screenMockup = null, bool? design = null)
    {
        var cleanName = RequireName(name);
        var type = StoredContentType(contentType, cleanName);
        // A short connection for the existence check, disposed before the first byte is written: a slow upload must not pin a pooled connection.
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            await RequireWorkItemAsync(connection, workItemId, cancellationToken);
        }

        var storageRef = NewRef();
        var (size, storedType, sanitized) = await PutAsync(storageRef, content, cleanName, type, maxBytes ?? limits.MaxBytes, cancellationToken);
        var searchText = await SearchTextAsync(storageRef, cleanName, storedType, size, cancellationToken);
        return new StagedAttachment(Guid.NewGuid(), workItemId, cleanName, storedType, size, storageRef, sanitized, searchText, source, screenMockup, design);
    }

    public async Task<IReadOnlyList<AttachmentDto>> CommitStagedAsync(Guid workItemId, IReadOnlyList<StagedAttachment> staged, Func<DbTransaction, CancellationToken, Task>? inTransaction = null, CancellationToken cancellationToken = default)
    {
        if (staged.Count == 0)
        {
            throw ApiException.Validation("There are no attachments to commit.");
        }

        if (staged.Any(s => s.WorkItemId != workItemId))
        {
            throw ApiException.Validation("Every attachment in a batch must belong to the same work item.");
        }

        if (staged.Select(s => s.Name).Distinct(StringComparer.Ordinal).Count() != staged.Count)
        {
            throw ApiException.Validation("A batch cannot hold two attachments with the same name.");
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        (IReadOnlyList<AttachmentRow> Rows, IReadOnlyList<(string Name, int Version)> DesignVersions) stored;
        try
        {
            stored = await CommitAsync(connection, workItemId, staged, inTransaction, cancellationToken);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // The item lock should leave no second live row to collide with; if one slipped through, it is replaced like any other.
            stored = await CommitAsync(connection, workItemId, staged, inTransaction, cancellationToken);
        }

        await PublishChangedAsync(connection, workItemId, cancellationToken);
        await PublishVersionsAsync(connection, workItemId, stored.DesignVersions, cancellationToken);
        return [.. stored.Rows.Select(r => r.ToDto(clock.GetUtcNow(), viewerZone.Zone))];
    }

    private async Task<(IReadOnlyList<AttachmentRow> Rows, IReadOnlyList<(string Name, int Version)> DesignVersions)> CommitAsync(NpgsqlConnection connection, Guid workItemId, IReadOnlyList<StagedAttachment> staged, Func<DbTransaction, CancellationToken, Task>? inTransaction, CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var locked = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            "SELECT id FROM work_item WHERE id = @workItemId FOR NO KEY UPDATE", new { workItemId }, transaction, cancellationToken: cancellationToken));
        if (locked is null)
        {
            throw ApiException.NotFound("That work item does not exist.");
        }

        var names = staged.Select(s => s.Name).ToArray();
        var liveElsewhere = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT coalesce(sum(size_bytes), 0)::bigint FROM attachment WHERE work_item_id = @workItemId AND archived_at IS NULL AND NOT (name = ANY(@names))",
            new { workItemId, names }, transaction, cancellationToken: cancellationToken));
        if (liveElsewhere + staged.Sum(s => s.SizeBytes) > limits.MaxItemBytes)
        {
            throw ApiException.Validation(limits.ItemFullMessage);
        }

        if (!staged.All(s => s.Source?.Via == AttachmentSource.AgentLogUploadVia))
        {
            await RefuseRunLogNameAsync(connection, transaction, workItemId, names, cancellationToken);
        }

        var now = clock.GetUtcNow();
        var isFeature = await IsFeatureAsync(connection, transaction, workItemId, cancellationToken);
        var previous = await LiveMarksAsync(connection, transaction, workItemId, names, cancellationToken);
        var marks = staged.Select(s => ScreenMockupRules.Resolve(s.ScreenMockup, previous.Contains(s.Name), isFeature, s.Name, s.ContentType)).ToArray();
        var previousDesigns = await LiveDesignsAsync(connection, transaction, workItemId, names, cancellationToken);
        var designMarks = staged.Select(s => DesignMarkRules.Resolve(s.Design, previousDesigns.Contains(s.Name), isFeature, s.Name, s.ContentType)).ToArray();
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE attachment SET archived_at = @now WHERE work_item_id = @workItemId AND name = ANY(@names) AND archived_at IS NULL",
            new { workItemId, names, now }, transaction, cancellationToken: cancellationToken));
        for (var i = 0; i < staged.Count; i++)
        {
            var row = staged[i];
            await InsertAsync(connection, transaction, new NewAttachment(row.Id, row.WorkItemId, row.Name, row.ContentType, row.SizeBytes, row.StorageRef, row.Sanitized, row.SearchText, row.Source, row.ScreenMockup, row.Design), marks[i], designMarks[i], now, cancellationToken);
        }

        if (inTransaction is not null)
        {
            await inTransaction(transaction, cancellationToken);
        }

        var ids = staged.Select(s => s.Id).ToArray();
        var rows = (await connection.QueryAsync<AttachmentRow>(new CommandDefinition(
            $"SELECT {AttachmentRow.Columns} {AttachmentRow.From} WHERE a.id = ANY(@ids) AND a.archived_at IS NULL",
            new { ids }, transaction, cancellationToken: cancellationToken))).ToDictionary(r => r.Id);
        var designVersions = new List<(string Name, int Version)>();
        for (var i = 0; i < staged.Count; i++)
        {
            if (designMarks[i])
            {
                designVersions.Add((staged[i].Name, await VersionOfAsync(connection, transaction, workItemId, staged[i].Name, cancellationToken)));
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return ([.. staged.Select(s => rows[s.Id])], designVersions);
    }

    private async Task InsertAsync(NpgsqlConnection connection, DbTransaction transaction, NewAttachment row, bool screenMockup, bool design, DateTimeOffset now, CancellationToken cancellationToken)
        => await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at, search_text, agent_name, uploaded_via, sanitized, screen_mockup, design)
            VALUES (@id, @workItemId, @name, @type, @size, @storageRef, @uploader, @now, @searchText, @agentName, @via, @sanitized, @screenMockup, @design)
            """,
            new
            {
                row.Id, row.WorkItemId, row.Name, type = row.ContentType, size = row.Size, row.StorageRef, uploader = currentUser.Id, now,
                row.SearchText, agentName = row.Source?.AgentName, via = row.Source?.Via, row.Sanitized, screenMockup, design,
            },
            transaction, cancellationToken: cancellationToken));

    private async Task<string?> SearchTextAsync(string storageRef, string name, string contentType, long size, CancellationToken cancellationToken)
        => AttachmentKinds.Of(name, contentType) == AttachmentKind.Markdown && size <= MaxSearchTextBytes
            ? await ReadTextAsync(storageRef, cancellationToken)
            : null;

    // One transaction per item at a time: the item row is locked, so the cap check and the archive-then-insert see each other's commits.
    private async Task<(AttachmentRow Row, int? DesignVersion)> StoreAsync(NpgsqlConnection connection, NewAttachment row, CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT id FROM work_item WHERE id = @workItemId FOR NO KEY UPDATE", new { row.WorkItemId }, transaction, cancellationToken: cancellationToken));
        var liveElsewhere = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT coalesce(sum(size_bytes), 0)::bigint FROM attachment WHERE work_item_id = @workItemId AND archived_at IS NULL AND name <> @name",
            new { row.WorkItemId, row.Name }, transaction, cancellationToken: cancellationToken));
        if (liveElsewhere + row.Size > limits.MaxItemBytes)
        {
            throw ApiException.Validation(limits.ItemFullMessage);
        }

        await RefuseRunLogNameAsync(connection, transaction, row.WorkItemId, [row.Name], cancellationToken);
        var isFeature = await IsFeatureAsync(connection, transaction, row.WorkItemId, cancellationToken);
        var previous = await LiveMarksAsync(connection, transaction, row.WorkItemId, [row.Name], cancellationToken);
        var screenMockup = ScreenMockupRules.Resolve(row.ScreenMockup, previous.Contains(row.Name), isFeature, row.Name, row.ContentType);
        var previousDesigns = await LiveDesignsAsync(connection, transaction, row.WorkItemId, [row.Name], cancellationToken);
        var design = DesignMarkRules.Resolve(row.Design, previousDesigns.Contains(row.Name), isFeature, row.Name, row.ContentType);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE attachment SET archived_at = @now WHERE work_item_id = @workItemId AND name = @name AND archived_at IS NULL",
            new { row.WorkItemId, row.Name, now = clock.GetUtcNow() }, transaction, cancellationToken: cancellationToken));
        await InsertAsync(connection, transaction, row, screenMockup, design, clock.GetUtcNow(), cancellationToken);
        // Read before the commit releases the lock: afterwards a racing upload of the same name could already have replaced this row.
        var stored = await connection.QuerySingleAsync<AttachmentRow>(new CommandDefinition(SelectLive, new { row.Id }, transaction, cancellationToken: cancellationToken));
        var designVersion = design ? await VersionOfAsync(connection, transaction, row.WorkItemId, row.Name, cancellationToken) : (int?)null;
        await transaction.CommitAsync(cancellationToken);
        return (stored, designVersion);
    }

    public async Task<AttachmentDto> SetScreenMockupAsync(Guid id, bool screenMockup, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var workItemId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            "SELECT work_item_id FROM attachment WHERE id = @id AND archived_at IS NULL", new { id }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("That attachment does not exist.");
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT id FROM work_item WHERE id = @workItemId FOR NO KEY UPDATE", new { workItemId }, transaction, cancellationToken: cancellationToken));
        // Read again under the item lock: a racing replace may have archived the row.
        var row = await connection.QuerySingleOrDefaultAsync<AttachmentRow>(new CommandDefinition(SelectLive, new { id }, transaction, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("That attachment does not exist.");
        var changed = row.ScreenMockup != screenMockup;
        if (changed)
        {
            if (screenMockup)
            {
                ScreenMockupRules.RequireMarkable(await IsFeatureAsync(connection, transaction, workItemId, cancellationToken), row.Name, row.ContentType);
            }

            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE attachment SET screen_mockup = @screenMockup WHERE id = @id", new { id, screenMockup }, transaction, cancellationToken: cancellationToken));
            row = row with { ScreenMockup = screenMockup };
        }

        await transaction.CommitAsync(cancellationToken);
        if (changed)
        {
            await PublishChangedAsync(connection, workItemId, cancellationToken);
        }

        return row.ToDto(clock.GetUtcNow(), viewerZone.Zone);
    }

    public async Task<AttachmentDto> SetDesignAsync(Guid id, bool design, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var workItemId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            "SELECT work_item_id FROM attachment WHERE id = @id AND archived_at IS NULL", new { id }, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("That attachment does not exist.");
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT id FROM work_item WHERE id = @workItemId FOR NO KEY UPDATE", new { workItemId }, transaction, cancellationToken: cancellationToken));
        var row = await connection.QuerySingleOrDefaultAsync<AttachmentRow>(new CommandDefinition(SelectLive, new { id }, transaction, cancellationToken: cancellationToken))
            ?? throw ApiException.NotFound("That attachment does not exist.");
        var changed = row.Design != design;
        if (changed)
        {
            if (design)
            {
                DesignMarkRules.RequireMarkable(await IsFeatureAsync(connection, transaction, workItemId, cancellationToken), row.Name, row.ContentType);
            }

            await connection.ExecuteAsync(new CommandDefinition(
                "UPDATE attachment SET design = @design WHERE id = @id", new { id, design }, transaction, cancellationToken: cancellationToken));
            row = row with { Design = design };
        }

        await transaction.CommitAsync(cancellationToken);
        if (changed)
        {
            await PublishChangedAsync(connection, workItemId, cancellationToken);
        }

        return row.ToDto(clock.GetUtcNow(), viewerZone.Zone);
    }

    // Counts every row with this name on the item, archived ones included, oldest first: the number of the newest (DesignVersionDto.Version).
    private static async Task<int> VersionOfAsync(NpgsqlConnection connection, DbTransaction transaction, Guid workItemId, string name, CancellationToken cancellationToken)
        => await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT count(*)::int FROM attachment WHERE work_item_id = @workItemId AND name = @name", new { workItemId, name }, transaction, cancellationToken: cancellationToken));

    private async Task PublishVersionsAsync(NpgsqlConnection connection, Guid workItemId, IReadOnlyList<(string Name, int Version)> versions, CancellationToken cancellationToken)
    {
        if (versions.Count == 0)
        {
            return;
        }

        var projectId = await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
            "SELECT project_id FROM work_item WHERE id = @workItemId", new { workItemId }, cancellationToken: cancellationToken));
        foreach (var (name, version) in versions)
        {
            await events.PublishAsync(new DesignReviewChanged(projectId, workItemId, name, DesignReviewChange.Version, version));
        }
    }

    private static async Task<bool> IsFeatureAsync(NpgsqlConnection connection, DbTransaction transaction, Guid workItemId, CancellationToken cancellationToken)
        => await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT type = 'feature' FROM work_item WHERE id = @workItemId", new { workItemId }, transaction, cancellationToken: cancellationToken));

    // The names among these that have a live marked file: what a replacement without a value carries forward.
    private static async Task<HashSet<string>> LiveMarksAsync(NpgsqlConnection connection, DbTransaction transaction, Guid workItemId, string[] names, CancellationToken cancellationToken)
        => [.. await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT name FROM attachment WHERE work_item_id = @workItemId AND name = ANY(@names) AND archived_at IS NULL AND screen_mockup",
            new { workItemId, names }, transaction, cancellationToken: cancellationToken))];

    // The same for the design mark.
    private static async Task<HashSet<string>> LiveDesignsAsync(NpgsqlConnection connection, DbTransaction transaction, Guid workItemId, string[] names, CancellationToken cancellationToken)
        => [.. await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT name FROM attachment WHERE work_item_id = @workItemId AND name = ANY(@names) AND archived_at IS NULL AND design",
            new { workItemId, names }, transaction, cancellationToken: cancellationToken))];

    // D10: a live attachment referenced by agent_session.run_log_attachment_id is an admin-only run log. An upload of the same name would archive
    // it (the name is fixed and session ids are visible to members), so any upload but the agent-log link's own is refused. Runs under the item lock.
    private static async Task RefuseRunLogNameAsync(NpgsqlConnection connection, DbTransaction transaction, Guid workItemId, string[] names, CancellationToken cancellationToken)
    {
        var reserved = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            """
            SELECT EXISTS (
                SELECT 1 FROM attachment a JOIN agent_session s ON s.run_log_attachment_id = a.id
                WHERE a.work_item_id = @workItemId AND a.name = ANY(@names) AND a.archived_at IS NULL)
            """,
            new { workItemId, names }, transaction, cancellationToken: cancellationToken));
        if (reserved)
        {
            throw ApiException.Validation(RunLogNameReserved);
        }
    }

    private sealed record NewAttachment(Guid Id, Guid WorkItemId, string Name, string ContentType, long Size, string StorageRef, bool Sanitized, string? SearchText, AttachmentSource? Source, bool? ScreenMockup, bool? Design);

    // A Markdown file over this size is stored but not searchable by its text.
    private const long MaxSearchTextBytes = 1024 * 1024;

    private const int MaxNameLength = 255;

    private const int MaxContentTypeLength = 255;

    private static string NewRef() => $"attachments/{Guid.NewGuid():N}";

    // A content type the browser would not accept becomes a download of unknown type, never an error or a header the response
    // cannot carry. Only the media type and a charset are kept, and a result over MaxContentTypeLength falls back too.
    private static string CleanContentType(string? contentType)
    {
        if (!MediaTypeHeaderValue.TryParse(contentType, out var parsed) || !parsed.MediaType.HasValue)
        {
            return FallbackContentType;
        }

        var clean = parsed.Charset.HasValue ? $"{parsed.MediaType.Value}; charset={parsed.Charset.Value}" : parsed.MediaType.Value;
        return clean.Length > MaxContentTypeLength || clean.Any(char.IsControl) ? FallbackContentType : clean;
    }

    // A file that arrives with no usable type (missing or octet-stream) and a video name is stored under that video's type, so it is
    // kind Video and plays with ranges. A declared type is never overridden, and the bytes are never sniffed.
    private static string StoredContentType(string? contentType, string name)
    {
        var clean = CleanContentType(contentType);
        if (!clean.Equals(FallbackContentType, StringComparison.OrdinalIgnoreCase) && !clean.Equals(BinaryOctetStream, StringComparison.OrdinalIgnoreCase))
        {
            return clean;
        }

        return Path.GetExtension(name).ToUpperInvariant() switch
        {
            ".MP4" or ".M4V" => "video/mp4",
            ".WEBM" => "video/webm",
            ".MOV" => "video/quicktime",
            _ => clean,
        };
    }

    private static string RequireName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw ApiException.Validation("An attachment needs a name.");
        }

        var trimmed = AttachmentNames.Clean(name);
        if (trimmed.Length == 0)
        {
            throw ApiException.Validation("An attachment needs a name.");
        }

        if (trimmed.Length > MaxNameLength)
        {
            throw ApiException.Validation($"An attachment name is at most {MaxNameLength} characters.");
        }

        if (trimmed.Any(char.IsControl))
        {
            throw ApiException.Validation("An attachment name cannot contain control characters.");
        }

        if (trimmed.Any(IsBidiControl))
        {
            throw ApiException.Validation("An attachment name cannot contain direction-control characters.");
        }

        return trimmed;
    }

    // The embedding, override and isolate controls: they make a name display as something other than what is stored.
    private static bool IsBidiControl(char c) => c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069';

    // The text of a stored file for search. Postgres text cannot hold NUL, so those are dropped.
    private async Task<string?> ReadTextAsync(string storageRef, CancellationToken cancellationToken)
    {
        var blob = await blobs.GetAsync(storageRef, cancellationToken);
        if (blob is null)
        {
            return null;
        }

        await using (blob.Content)
        {
            using var reader = new StreamReader(blob.Content);
            return (await reader.ReadToEndAsync(cancellationToken)).Replace("\0", string.Empty, StringComparison.Ordinal);
        }
    }

    // An SVG is read whole (it is within the file limit), cleaned, and the cleaned bytes are stored as image/svg+xml whatever
    // type was declared. Bytes that are not an SVG document are kept as they came but as an opaque download type, never an image.
    private async Task<(long Size, string ContentType, bool Sanitized)> PutAsync(string storageRef, Stream content, string name, string contentType, long maxBytes, CancellationToken cancellationToken)
    {
        await using var limited = new CountingLimitStream(content, maxBytes);
        if (!IsSvg(name, contentType))
        {
            return (await blobs.PutAsync(storageRef, limited, contentType, cancellationToken), contentType, false);
        }

        using var buffer = new MemoryStream();
        await limited.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        if (!SvgSanitizer.TrySanitize(buffer, out var clean))
        {
            buffer.Position = 0;
            return (await blobs.PutAsync(storageRef, buffer, FallbackContentType, cancellationToken), FallbackContentType, false);
        }

        await using var cleanStream = new MemoryStream(clean);
        return (await blobs.PutAsync(storageRef, cleanStream, SvgContentType, cancellationToken), SvgContentType, true);
    }

    private static bool IsSvg(string name, string contentType)
        => Path.GetExtension(name).Equals(".svg", StringComparison.OrdinalIgnoreCase) || contentType.StartsWith(SvgContentType, StringComparison.OrdinalIgnoreCase);

    private async Task PublishChangedAsync(NpgsqlConnection connection, Guid workItemId, CancellationToken cancellationToken)
    {
        var projectId = await connection.ExecuteScalarAsync<Guid>(new CommandDefinition(
            "SELECT project_id FROM work_item WHERE id = @workItemId", new { workItemId }, cancellationToken: cancellationToken));
        await events.PublishAsync(new AttachmentsChanged(projectId, workItemId));
    }

    private static async Task RequireWorkItemAsync(NpgsqlConnection connection, Guid workItemId, CancellationToken cancellationToken)
    {
        var exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM work_item WHERE id = @workItemId)", new { workItemId }, cancellationToken: cancellationToken));
        if (!exists)
        {
            throw ApiException.NotFound("That work item does not exist.");
        }
    }
}
