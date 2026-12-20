using Dapper;
using Npgsql;
using ShipLean.Application.Storage;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos.Assets;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Demos.Assets;

// Opens the bytes of a live asset's file. A removed asset, a replaced file and another project's asset are all 404. The caller disposes the content.
// Audio and video open as a seekable stream so a player can be given ranges; everything else streams from the start.
public sealed class DemoAssetFiles(NpgsqlDataSource dataSource, IBlobStore blobs) : IDemoAssetFiles
{
    private const string NotFound = "That asset does not exist.";

    private const string Columns =
        "SELECT a.id, a.name AS fileName, a.content_type AS contentType, a.size_bytes AS sizeBytes, a.storage_ref AS storageRef, a.sanitized " +
        "FROM demo_asset d JOIN attachment a ON a.id = d.attachment_id ";

    private const string CurrentFile = Columns + "WHERE d.id = @id AND d.project_id = @projectId AND d.archived_at IS NULL AND a.archived_at IS NULL";

    private const string ExactFile = Columns + "WHERE a.id = @id AND d.project_id = @projectId AND d.archived_at IS NULL AND a.archived_at IS NULL";

    private sealed record Row(Guid Id, string FileName, string ContentType, long SizeBytes, string StorageRef, bool Sanitized);

    public Task<DemoAssetContent> OpenAsync(Guid projectId, Guid assetId, CancellationToken cancellationToken = default)
        => OpenAsync(CurrentFile, projectId, assetId, cancellationToken);

    public Task<DemoAssetContent> OpenExactAsync(Guid projectId, Guid attachmentId, CancellationToken cancellationToken = default)
        => OpenAsync(ExactFile, projectId, attachmentId, cancellationToken);

    private async Task<DemoAssetContent> OpenAsync(string sql, Guid projectId, Guid id, CancellationToken cancellationToken)
    {
        Row row;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(sql, new { id, projectId }, cancellationToken: cancellationToken))
                ?? throw ApiException.NotFound(NotFound);
        }

        Stream content;
        if (IsPlayable(row.ContentType))
        {
            // Decided before a header is written: a stream that opens lazily would otherwise fail halfway through the response.
            content = await blobs.ExistsAsync(row.StorageRef, cancellationToken)
                ? new BlobRangeStream(blobs, row.StorageRef, row.SizeBytes)
                : throw ApiException.NotFound(NotFound);
        }
        else
        {
            content = (await blobs.GetAsync(row.StorageRef, cancellationToken) ?? throw ApiException.NotFound(NotFound)).Content;
        }

        return new DemoAssetContent(row.Id, row.FileName, row.ContentType, content, AttachmentKinds.IsInlineImage(row.ContentType, row.Sanitized));
    }

    private static bool IsPlayable(string contentType)
    {
        var mediaType = contentType.Split(';')[0].Trim();
        return AttachmentKinds.VideoTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase)
            || AttachmentKinds.AudioTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase);
    }
}
