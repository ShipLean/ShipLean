using Dapper;
using Npgsql;
using ShipLean.Application.Storage;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Events;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.Videos;

// publish_video's write and the item page's Retry. The row and its upload links are written in one transaction, so a link always has its row.
public sealed class ItemVideos(NpgsqlDataSource dataSource, ITransferTokens tokens, ICurrentUser currentUser, AttachmentLimits limits, IProjectEvents events) : IItemVideos
{
    // As long as a sprint demo's link: the agent may render the video after it asks.
    public static readonly TimeSpan UploadLifetime = TimeSpan.FromHours(24);

    public async Task<ItemVideoUploadLink> CreateAsync(NewItemVideo video, CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid();
        var fileName = ItemVideoText.FileName(video.Title);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO item_video (id, work_item_id, title, description, visibility, requested_by, tags, category_id, language, playlist_id)
            VALUES (@id, @workItemId, @title, @description, @visibility, @requestedBy, @tags, @categoryId, @language, @playlistId)
            """,
            new
            {
                id, video.WorkItemId, video.Title, video.Description, visibility = video.Visibility?.ToString().ToLowerInvariant(), requestedBy = currentUser.Id,
                tags = (video.Tags ?? []).ToArray(), video.CategoryId, video.Language, video.PlaylistId,
            },
            transaction, cancellationToken: cancellationToken));
        var issued = await tokens.IssueAsync(
            new NewTransfer(
                TransferKind.Video, video.WorkItemId, null, fileName, "video/mp4", currentUser.Id, video.AuthorizationId, video.AgentStamp, UploadLifetime, VideoId: id),
            transaction, cancellationToken);
        var thumbnail = video.Thumbnail ? await IssueThumbnailAsync(connection, transaction, video, id, fileName, cancellationToken) : null;
        await transaction.CommitAsync(cancellationToken);

        var origin = video.BaseUrl.TrimEnd('/');
        return new ItemVideoUploadLink(
            id, fileName, $"{origin}/api/uploads/video?token={Uri.EscapeDataString(issued.Token)}", issued.ExpiresAt, limits.MaxDemoBytes,
            thumbnail is null ? null : $"{origin}/api/uploads/video/thumbnail?token={Uri.EscapeDataString(thumbnail.Token)}",
            thumbnail is null ? null : ItemVideoText.MaxThumbnailBytes);
    }

    // The thumbnail's link, named after the video's file; the video waits for it until it lands or this expires (thumbnail_expires_at).
    private async Task<IssuedTransfer> IssueThumbnailAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, NewItemVideo video, Guid id, string fileName, CancellationToken cancellationToken)
    {
        var issued = await tokens.IssueAsync(
            new NewTransfer(
                TransferKind.VideoThumbnail, video.WorkItemId, null, fileName, "image/jpeg", currentUser.Id, video.AuthorizationId, video.AgentStamp, UploadLifetime,
                VideoId: id),
            transaction, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE item_video SET thumbnail_expires_at = @expiresAt WHERE id = @id", new { id, expiresAt = issued.ExpiresAt }, transaction, cancellationToken: cancellationToken));
        return issued;
    }

    public async Task RetryYouTubeAsync(Guid attachmentId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var retried = await connection.QuerySingleOrDefaultAsync<Retried>(new CommandDefinition(
            """
            UPDATE item_video v SET youtube_state = 'pending', youtube_failure = NULL, youtube_warning = NULL, youtube_video_id = NULL, youtube_privacy = NULL,
                youtube_attempted_at = NULL
            FROM attachment a
            WHERE v.attachment_id = @attachmentId AND a.id = v.attachment_id AND a.archived_at IS NULL AND v.youtube_state = 'failed'
            RETURNING a.work_item_id AS WorkItemId, (SELECT w.project_id FROM work_item w WHERE w.id = a.work_item_id) AS ProjectId
            """,
            new { attachmentId }, cancellationToken: cancellationToken));
        if (retried is null)
        {
            var exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT EXISTS (SELECT 1 FROM item_video v JOIN attachment a ON a.id = v.attachment_id WHERE v.attachment_id = @attachmentId AND a.archived_at IS NULL)",
                new { attachmentId }, cancellationToken: cancellationToken));
            throw exists ? ApiException.Conflict("The YouTube upload hasn't failed.") : ApiException.NotFound("That video was not found.");
        }

        await events.PublishAsync(new AttachmentsChanged(retried.ProjectId, retried.WorkItemId));
    }

    private sealed record Retried(Guid WorkItemId, Guid ProjectId);
}
