using System.Data.Common;
using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using ShipLean.Application.Features.Demos.Upload;
using ShipLean.Application.Images;
using ShipLean.Application.Storage;
using ShipLean.Application.Uploads;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Mcp;
using ShipLean.Contracts.Videos;

namespace ShipLean.Application.Features.Demos.Videos;

// PUT api/uploads/video?token= with the MP4 as the raw body (curl -T). Like a demo upload: any token that isn't live, a member who no longer is one and
// a video that already has its file all answer the same 404; the token is claimed before a byte of the body is read and given back on any failure, so the
// link can be retried until it expires. The file is staged first, then committed with the row's pointer under the item lock. The token is never logged.
// PUT api/uploads/video/thumbnail?token= does the same for the thumbnail publish_video asked for: a PNG or JPEG of at most 2 MB, attached beside the video.
public sealed class ItemVideoUploads(ITransferTokens tokens, IProjectAccess access, IAttachmentStore attachments, AttachmentLimits limits) : IItemVideoUploads
{
    public const string Via = "publish_video";

    private sealed record Landed(string State, string ItemKey, string ProjectKey, string BaseUrl);

    public Task<ItemVideoUploadedDto> UploadAsync(string token, HttpRequest request, CancellationToken cancellationToken = default)
        => UploadAsync(TransferKind.Video, token, request, ReadAndCommitAsync, cancellationToken);

    public Task<ItemVideoUploadedDto> UploadThumbnailAsync(string token, HttpRequest request, CancellationToken cancellationToken = default)
        => UploadAsync(TransferKind.VideoThumbnail, token, request, ReadAndCommitThumbnailAsync, cancellationToken);

    private async Task<ItemVideoUploadedDto> UploadAsync(
        TransferKind kind, string token, HttpRequest request, Func<TransferGrant, string, HttpRequest, CancellationToken, Task<ItemVideoUploadedDto>> commit,
        CancellationToken cancellationToken)
    {
        var grant = await tokens.FindAsync(kind, token, cancellationToken);
        if (grant?.VideoId is null)
        {
            throw NotValid();
        }

        // The request acts as the token's user from here on (ICurrentUser reads the principal).
        request.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, grant.UserId.ToString())], "video-token"));
        await RequireMemberAsync(grant, cancellationToken);
        if (!await tokens.ClaimAsync(token, cancellationToken))
        {
            throw NotValid();
        }

        try
        {
            return await commit(grant, token, request, cancellationToken);
        }
        catch
        {
            await tokens.ReleaseAsync(token, CancellationToken.None);
            throw;
        }
    }

    private static ApiException NotValid() => ApiException.NotFound("That upload link is not valid.");

    private async Task RequireMemberAsync(TransferGrant grant, CancellationToken cancellationToken)
    {
        try
        {
            await access.RequireAsync(ProjectItem.WorkItem, grant.WorkItemId, ProjectRole.Member, cancellationToken);
        }
        catch (ApiException refusal) when (refusal.Code == ApiErrorCodes.NotFound)
        {
            throw NotValid();
        }
    }

    private async Task<ItemVideoUploadedDto> ReadAndCommitAsync(TransferGrant grant, string token, HttpRequest request, CancellationToken cancellationToken)
    {
        // The store counts the video's bytes against the demo limit, so Kestrel's cap (30 MB by default) is lifted, as for any upload.
        if (request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } cap)
        {
            cap.MaxRequestBodySize = null;
        }

        var video = await Mp4Sniff.CheckedAsync(request.Body, cancellationToken);
        var staged = await attachments.StageAsync(
            grant.WorkItemId, grant.Name, "video/mp4", video, new AttachmentSource(grant.AgentStamp, Via), limits.MaxDemoBytes, cancellationToken);

        Landed? landed = null;
        await attachments.CommitStagedAsync(
            grant.WorkItemId, [staged], async (transaction, inner) => landed = await PointAsync(transaction, grant, token, staged.Id, inner), cancellationToken);
        return new ItemVideoUploadedDto(
            landed!.ItemKey, staged.Id, staged.Name, staged.SizeBytes, landed.State == "pending", McpOpenUrls.WorkItem(landed.BaseUrl, landed.ProjectKey, landed.ItemKey));
    }

    private async Task<ItemVideoUploadedDto> ReadAndCommitThumbnailAsync(TransferGrant grant, string token, HttpRequest request, CancellationToken cancellationToken)
    {
        var tooLarge = ApiException.Validation($"The thumbnail can be at most {ItemVideoText.MaxThumbnailBytes / (1024 * 1024)} MB.", "thumbnail");
        var image = await MultipartUpload.ReadAllAsync(request.Body, ItemVideoText.MaxThumbnailBytes, tooLarge, cancellationToken);
        var contentType = PhotoFormat.Sniff(image);
        if (contentType is not ("image/png" or "image/jpeg"))
        {
            throw ApiException.Validation("The thumbnail must be a PNG or a JPEG.", "thumbnail");
        }

        var staged = await attachments.StageAsync(
            grant.WorkItemId, ItemVideoText.ThumbnailFileName(grant.Name, contentType), contentType, new MemoryStream(image),
            new AttachmentSource(grant.AgentStamp, Via), ItemVideoText.MaxThumbnailBytes, cancellationToken);

        Landed? landed = null;
        await attachments.CommitStagedAsync(
            grant.WorkItemId, [staged], async (transaction, inner) => landed = await PointThumbnailAsync(transaction, grant, token, staged.Id, inner), cancellationToken);
        return new ItemVideoUploadedDto(
            landed!.ItemKey, staged.Id, staged.Name, staged.SizeBytes, landed.State == "pending", McpOpenUrls.WorkItem(landed.BaseUrl, landed.ProjectKey, landed.ItemKey));
    }

    // As PointAsync, for the thumbnail: the row's state is left alone (the publisher sees the thumbnail has landed). State is the channel's, as for the video.
    private async Task<Landed> PointThumbnailAsync(DbTransaction transaction, TransferGrant grant, string token, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await tokens.IsRevokedAsync(token, transaction, cancellationToken))
        {
            throw NotValid();
        }

        return await transaction.Connection!.QuerySingleOrDefaultAsync<Landed>(new CommandDefinition(
            """
            UPDATE item_video v SET thumbnail_attachment_id = @attachmentId
            WHERE v.id = @videoId AND v.work_item_id = @workItemId AND v.thumbnail_attachment_id IS NULL
            RETURNING CASE WHEN EXISTS (
                    SELECT 1 FROM project_youtube_channel c JOIN work_item w ON w.project_id = c.project_id
                    WHERE w.id = v.work_item_id AND c.status = 'connected' AND c.archived_at IS NULL)
                    THEN 'pending' ELSE 'none' END AS State,
                (SELECT w.key FROM work_item w WHERE w.id = v.work_item_id) AS ItemKey,
                (SELECT p.key FROM work_item w JOIN project p ON p.id = w.project_id WHERE w.id = v.work_item_id) AS ProjectKey,
                (SELECT i.base_url FROM instance_settings i LIMIT 1) AS BaseUrl
            """,
            new { attachmentId, videoId = grant.VideoId, workItemId = grant.WorkItemId }, transaction, cancellationToken: cancellationToken)) ?? throw NotValid();
    }

    // Runs on the commit's transaction, after the item row lock. A row that already has its file throws, so the new attachment rolls back.
    private async Task<Landed> PointAsync(DbTransaction transaction, TransferGrant grant, string token, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await tokens.IsRevokedAsync(token, transaction, cancellationToken))
        {
            throw NotValid();
        }

        return await transaction.Connection!.QuerySingleOrDefaultAsync<Landed>(new CommandDefinition(
            """
            UPDATE item_video v SET
                attachment_id = @attachmentId,
                delivered_at = now(),
                youtube_state = CASE WHEN EXISTS (
                    SELECT 1 FROM project_youtube_channel c JOIN work_item w ON w.project_id = c.project_id
                    WHERE w.id = v.work_item_id AND c.status = 'connected' AND c.archived_at IS NULL)
                    THEN 'pending' ELSE 'none' END
            WHERE v.id = @videoId AND v.work_item_id = @workItemId AND v.attachment_id IS NULL
            RETURNING v.youtube_state AS State,
                (SELECT w.key FROM work_item w WHERE w.id = v.work_item_id) AS ItemKey,
                (SELECT p.key FROM work_item w JOIN project p ON p.id = w.project_id WHERE w.id = v.work_item_id) AS ProjectKey,
                (SELECT i.base_url FROM instance_settings i LIMIT 1) AS BaseUrl
            """,
            new { attachmentId, videoId = grant.VideoId, workItemId = grant.WorkItemId }, transaction, cancellationToken: cancellationToken)) ?? throw NotValid();
    }
}
