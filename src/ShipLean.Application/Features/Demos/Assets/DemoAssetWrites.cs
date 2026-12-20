using System.Data.Common;
using Dapper;
using Npgsql;
using ShipLean.Application.Storage;
using ShipLean.Contracts;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Assets;

// Saves, replaces, removes and restores a project's assets. An asset's file is a row of attachment owned by the project, with its bytes in the blob store;
// the demo_asset row points at the current one. The caller has checked the admin role. Rows are never deleted: removing archives the asset and its file together.
// The unique index on the live lower-cased name decides two saves of one name at once; the loser's new blob is deleted.
public sealed class DemoAssetWrites(NpgsqlDataSource dataSource, ICurrentUser currentUser, IBlobStore blobs, TimeProvider clock, AttachmentLimits limits) : IDemoAssetWrites
{
    private const int MaxNameLength = 120;

    private const int MaxNoteLength = 500;

    private const int MaxSourceLength = 300;

    private const string LiveNameIndex = "ux_demo_asset_live_name";

    private const string NotFound = "That asset does not exist.";

    private const string KindMessage = "Pick a kind: music, voice, logo, image, font, clip or other.";

    private const string NameMessage = "Give the asset a name of 1 to 120 characters.";

    private const string NameInUse = "This project already has an asset with that name. Choose another name, or replace its file instead.";

    private const string BlobDeleted = "That file has been deleted, so it can't be restored.";

    private const string NameTakenSql =
        "SELECT EXISTS (SELECT 1 FROM demo_asset WHERE project_id = @projectId AND lower(name) = lower(@name) AND archived_at IS NULL AND id IS DISTINCT FROM @assetId)";

    private const string InsertFileSql =
        """
        INSERT INTO attachment (id, project_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at, agent_name, uploaded_via, sanitized)
        VALUES (@id, @projectId, @name, @type, @size, @storageRef, @uploader, @now, @agentName, @via, @sanitized)
        """;

    private sealed record StoredFile(Guid Id, string StorageRef, string Name, string Type, long Size, bool Sanitized);

    private sealed record Current(Guid AttachmentId, DateTimeOffset? ArchivedAt, DateTimeOffset? BlobDeletedAt);

    public async Task<DemoAssetFields> CheckAsync(Guid projectId, Guid? assetId, DemoAssetFields fields, CancellationToken cancellationToken = default)
    {
        var clean = Clean(fields);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        if (assetId is { } id)
        {
            var live = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT EXISTS (SELECT 1 FROM demo_asset WHERE id = @id AND project_id = @projectId AND archived_at IS NULL)", new { id, projectId }, cancellationToken: cancellationToken));
            if (!live)
            {
                throw ApiException.NotFound(NotFound);
            }
        }

        await RequireNameFreeAsync(connection, null, projectId, assetId, clean.Name, cancellationToken);
        return clean;
    }

    public async Task<Guid> AddAsync(Guid projectId, DemoAssetFields fields, DemoAssetUpload file, AttachmentSource? source = null, CancellationToken cancellationToken = default)
    {
        var clean = await CheckAsync(projectId, null, fields, cancellationToken);
        var stored = await StoreFileAsync(file, cancellationToken);
        var saved = false;
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            var now = clock.GetUtcNow();
            await InsertFileAsync(connection, transaction, projectId, stored, source, now, cancellationToken);
            var assetId = Guid.NewGuid();
            await RefuseTakenNameAsync(async () => await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO demo_asset (id, project_id, attachment_id, name, kind, when_to_use, source, created_by, created_at, updated_by, updated_at)
                VALUES (@assetId, @projectId, @attachmentId, @name, @kind, @whenToUse, @source, @user, @now, @user, @now)
                """,
                new { assetId, projectId, attachmentId = stored.Id, clean.Name, kind = KindText(clean.Kind), clean.WhenToUse, clean.Source, user = currentUser.Id, now },
                transaction, cancellationToken: cancellationToken)));
            // From here the rows may be saved, even if the request is cancelled or the answer is lost while the commit runs: a stray file is better than an asset without one.
            saved = true;
            await transaction.CommitAsync(CancellationToken.None);
            return assetId;
        }
        finally
        {
            await DiscardUnlessAsync(saved, stored.StorageRef);
        }
    }

    public async Task EditAsync(Guid projectId, Guid assetId, DemoAssetFields fields, DemoAssetUpload? file, AttachmentSource? source = null, CancellationToken cancellationToken = default)
    {
        var clean = await CheckAsync(projectId, assetId, fields, cancellationToken);
        var stored = file is null ? null : await StoreFileAsync(file, cancellationToken);
        var saved = false;
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            var now = clock.GetUtcNow();
            var oldFile = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                "SELECT attachment_id FROM demo_asset WHERE id = @assetId AND project_id = @projectId AND archived_at IS NULL FOR UPDATE",
                new { assetId, projectId }, transaction, cancellationToken: cancellationToken)) ?? throw ApiException.NotFound(NotFound);
            var fileId = oldFile;
            if (stored is not null)
            {
                await InsertFileAsync(connection, transaction, projectId, stored, source, now, cancellationToken);
                fileId = stored.Id;
                await connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE attachment SET archived_at = @now WHERE id = @oldFile AND archived_at IS NULL", new { oldFile, now }, transaction, cancellationToken: cancellationToken));
            }

            await RefuseTakenNameAsync(async () => await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE demo_asset SET attachment_id = @fileId, name = @name, kind = @kind, when_to_use = @whenToUse, source = @source, updated_by = @user, updated_at = @now
                WHERE id = @assetId
                """,
                new { assetId, fileId, clean.Name, kind = KindText(clean.Kind), clean.WhenToUse, clean.Source, user = currentUser.Id, now },
                transaction, cancellationToken: cancellationToken)));
            // From here the rows may be saved, even if the request is cancelled or the answer is lost while the commit runs: a stray file is better than an asset without one.
            saved = true;
            await transaction.CommitAsync(CancellationToken.None);
        }
        finally
        {
            if (stored is not null)
            {
                await DiscardUnlessAsync(saved, stored.StorageRef);
            }
        }
    }

    public async Task RemoveAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var fileId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            "UPDATE demo_asset SET archived_at = @now, updated_by = @user, updated_at = @now WHERE id = @assetId AND project_id = @projectId AND archived_at IS NULL RETURNING attachment_id",
            new { assetId, projectId, now, user = currentUser.Id }, transaction, cancellationToken: cancellationToken)) ?? throw ApiException.NotFound(NotFound);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE attachment SET archived_at = @now WHERE id = @fileId AND archived_at IS NULL", new { fileId, now }, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RestoreAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var current = await connection.QuerySingleOrDefaultAsync<Current>(new CommandDefinition(
            """
            SELECT d.attachment_id AS AttachmentId, d.archived_at AS ArchivedAt, a.blob_deleted_at AS BlobDeletedAt
            FROM demo_asset d JOIN attachment a ON a.id = d.attachment_id
            WHERE d.id = @assetId AND d.project_id = @projectId
            FOR UPDATE OF d, a
            """,
            new { assetId, projectId }, transaction, cancellationToken: cancellationToken)) ?? throw ApiException.NotFound(NotFound);
        if (current.ArchivedAt is null)
        {
            return;
        }

        if (current.BlobDeletedAt is not null)
        {
            throw ApiException.NotFound(BlobDeleted);
        }

        var now = clock.GetUtcNow();
        await RefuseTakenNameAsync(async () => await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE demo_asset SET archived_at = NULL, updated_by = @user, updated_at = @now WHERE id = @assetId",
            new { assetId, user = currentUser.Id, now }, transaction, cancellationToken: cancellationToken)));
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE attachment SET archived_at = NULL WHERE id = @fileId", new { fileId = current.AttachmentId }, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    // Trims and checks the fields, in the order of the form. An empty note is stored as null.
    private static DemoAssetFields Clean(DemoAssetFields fields)
    {
        var name = fields.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > MaxNameLength || name.Any(char.IsControl))
        {
            throw ApiException.Validation(NameMessage, "name");
        }

        if (!Enum.IsDefined(fields.Kind))
        {
            throw ApiException.Validation(KindMessage, "kind");
        }

        var note = Text(WithoutNulls(fields.WhenToUse), MaxNoteLength, "When to use it can be at most 500 characters.", "whenToUse");
        var source = Text(WithoutNulls(fields.Source), MaxSourceLength, "Source and licence can be at most 300 characters.", "source");
        return new DemoAssetFields(name, fields.Kind, note, source);
    }

    // Postgres text cannot hold a null character, so a note loses them before it is trimmed and counted.
    private static string? WithoutNulls(string? value) => value?.Replace("\0", string.Empty, StringComparison.Ordinal);

    private static string? Text(string? value, int max, string message, string field)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length > max ? throw ApiException.Validation(message, field) : trimmed;
    }

    private static string KindText(DemoAssetKind kind) => char.ToLowerInvariant(kind.ToString()[0]) + kind.ToString()[1..];

    private async Task<StoredFile> StoreFileAsync(DemoAssetUpload file, CancellationToken cancellationToken)
    {
        var name = AttachmentFiles.RequireName(file.FileName, "file");
        var type = AttachmentFiles.StoredContentType(file.ContentType, name, TypeOf);
        var storageRef = AttachmentFiles.NewRef();
        try
        {
            var (size, storedType, sanitized) = await AttachmentFiles.PutAsync(blobs, storageRef, file.Content, name, type, limits.MaxBytes, cancellationToken, "An asset", "file");
            return new StoredFile(Guid.NewGuid(), storageRef, name, storedType, size, sanitized);
        }
        catch
        {
            await blobs.DeleteAsync(storageRef, CancellationToken.None);
            throw;
        }
    }

    // The type an extension (upper case, with its dot) stands for: a video, or a sound, picture or font an asset may be.
    private static string? TypeOf(string extension) => extension switch
    {
        ".MP3" => "audio/mpeg",
        ".M4A" => "audio/mp4",
        ".AAC" => "audio/aac",
        ".WAV" => "audio/wav",
        ".OGG" => "audio/ogg",
        ".FLAC" => "audio/flac",
        ".PNG" => "image/png",
        ".JPG" or ".JPEG" => "image/jpeg",
        ".GIF" => "image/gif",
        ".WEBP" => "image/webp",
        ".SVG" => "image/svg+xml",
        ".WOFF2" => "font/woff2",
        ".WOFF" => "font/woff",
        ".TTF" => "font/ttf",
        ".OTF" => "font/otf",
        _ => AttachmentFiles.VideoTypeOf(extension),
    };

    private async Task InsertFileAsync(NpgsqlConnection connection, DbTransaction transaction, Guid projectId, StoredFile stored, AttachmentSource? source, DateTimeOffset now, CancellationToken cancellationToken)
        => await connection.ExecuteAsync(new CommandDefinition(
            InsertFileSql,
            new
            {
                id = stored.Id, projectId, name = stored.Name, type = stored.Type, size = stored.Size, storageRef = stored.StorageRef, uploader = currentUser.Id, now,
                agentName = source?.AgentName, via = source?.Via, sanitized = stored.Sanitized,
            },
            transaction, cancellationToken: cancellationToken));

    private static async Task RequireNameFreeAsync(NpgsqlConnection connection, DbTransaction? transaction, Guid projectId, Guid? assetId, string name, CancellationToken cancellationToken)
    {
        if (await connection.ExecuteScalarAsync<bool>(new CommandDefinition(NameTakenSql, new { projectId, assetId, name }, transaction, cancellationToken: cancellationToken)))
        {
            throw ApiException.Conflict(NameInUse, "name");
        }
    }

    // Runs a write of the asset row; the live-name index refusing it means another save took the name first.
    private static async Task RefuseTakenNameAsync(Func<Task> write)
    {
        try
        {
            await write();
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation && error.ConstraintName == LiveNameIndex)
        {
            throw ApiException.Conflict(NameInUse, "name");
        }
    }

    private async Task DiscardUnlessAsync(bool saved, string storageRef)
    {
        if (!saved)
        {
            await blobs.DeleteAsync(storageRef, CancellationToken.None);
        }
    }
}
