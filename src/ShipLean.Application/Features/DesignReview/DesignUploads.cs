using System.Security.Claims;
using Agoda.IoC.Core;
using Dapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Npgsql;
using ShipLean.Application.Features.DesignReview.Agent;
using ShipLean.Application.Storage;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.DesignReview;

// PUT api/uploads/design?token=: an agent's `curl -T` of the next version (C5). Anonymous: the designUpload token is the credential, and any token that is not live answers the same
// 404. The request acts as the token's user, then access and the gate run as for any other route; the token is claimed before a byte of the body is read; only a failure of the body, while the same batch is still working, gives it back, so only one PUT wins and a
// failed one can be retried. Refused unless the design has a batch working (a newer batch revokes older links, C5) and the body is HTML
// within the file limit. The name comes from the token only. The new version is attributed to the agent and has no human uploader, so a person commenting on it is not "the
// uploader" (E2's by_uploader). The batch records the version it returned in the same transaction that stores it; it stays working until the agent ends its turn (the reply).
[RegisterPerRequest]
public sealed class DesignUploads(
    ITransferTokens tokens, IProjectAccess access, IDesignReviewGate gate, IAttachmentStore attachments, AttachmentLimits limits, NpgsqlDataSource dataSource,
    IDesignSessions sessions, TimeProvider clock)
{
    public const string Via = "design_upload";
    public const string NotHtmlMessage = "The design must be a UTF-8 HTML page.";

    private const string NoBatchMessage = "This design has no batch with the agent, so there is nothing to return a version for.";

    private const int SniffBytes = 1024;
    private const int BufferSize = 16 * 1024;

    private const string WorkingSql =
        "SELECT id FROM design_batch WHERE work_item_id = @featureId AND design_name = @name AND state = 'working' ORDER BY created_at DESC, id DESC LIMIT 1";

    private const string RecordSql = "UPDATE design_batch SET returned_attachment_id = @attachmentId WHERE id = @batchId AND state = 'working'";

    private const string NoUploaderSql = "UPDATE attachment SET uploaded_by = NULL WHERE id = @attachmentId";

    public async Task<DesignUploaded> UploadAsync(string token, HttpRequest request, CancellationToken cancellationToken)
    {
        var grant = await tokens.FindAsync(TransferKind.DesignUpload, token, cancellationToken) ?? throw NotValid();
        // The request acts as the token's user from here on (ICurrentUser reads the principal).
        request.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, grant.UserId.ToString())], "upload-token"));
        Guid projectId;
        try
        {
            (projectId, _) = await access.RequireAsync(ProjectItem.WorkItem, grant.WorkItemId, ProjectRole.Member, cancellationToken);
        }
        catch (ApiException refusal) when (refusal.Code == ApiErrorCodes.NotFound)
        {
            throw NotValid();
        }

        await gate.RequireEnabledAsync(projectId, cancellationToken);
        if (!await tokens.ClaimAsync(token, cancellationToken))
        {
            throw NotValid();
        }

        var stored = await StoreAsync(token, grant, request, cancellationToken);
        return new DesignUploaded(stored, projectId, grant.UserId);
    }

    private static ApiException NotValid() => ApiException.NotFound("That upload link is not valid.");

    private async Task<AttachmentDto> StoreAsync(string token, TransferGrant grant, HttpRequest request, CancellationToken cancellationToken)
    {
        var batchId = await RequireWorkingBatchAsync(grant, cancellationToken);
        StagedAttachment staged;
        try
        {
            staged = await StageBodyAsync(grant, request, cancellationToken);
        }
        catch
        {
            // Only a failure of the body gives the token back, and only while the batch it was issued for is still working: after an End or a newer batch the link stays used.
            if (await IsWorkingAsync(batchId))
            {
                await tokens.ReleaseAsync(token, CancellationToken.None);
            }

            throw;
        }

        IReadOnlyList<AttachmentDto> stored;
        try
        {
            stored = await attachments.CommitStagedAsync(grant.WorkItemId, [staged], async (transaction, ct) =>
            {
                var connection = (NpgsqlConnection)transaction.Connection!;
                await connection.ExecuteAsync(new CommandDefinition(NoUploaderSql, new { attachmentId = staged.Id }, transaction, cancellationToken: ct));
                // Only the batch the pre-check found, and only while it is working; if it moved on meanwhile nothing is stored.
                var recorded = await connection.ExecuteAsync(new CommandDefinition(RecordSql, new { attachmentId = staged.Id, batchId }, transaction, cancellationToken: ct));
                if (recorded == 0)
                {
                    throw ApiException.Validation(NoBatchMessage);
                }
            }, cancellationToken);
        }
        catch
        {
            // A commit that fails for a reason that is not about the batch (no attachment space, a dropped connection) stores nothing, so while the batch is still working
            // the link is given back for a retry; a batch that moved on (the recorded == 0 refusal included) keeps it used.
            // CommitStagedAsync publishes after its transaction commits, so a throw can come after the version is stored: that keeps the link used.
            if (await IsWorkingAsync(batchId, staged.Id))
            {
                await tokens.ReleaseAsync(token, CancellationToken.None);
            }

            throw;
        }

        return stored.Single();
    }

    private async Task<bool> IsWorkingAsync(Guid batchId, Guid? storedId = null)
    {
        await using var connection = await dataSource.OpenConnectionAsync(CancellationToken.None);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition("SELECT EXISTS (SELECT 1 FROM design_batch WHERE id = @batchId AND state = 'working' AND (@storedId::uuid IS NULL OR returned_attachment_id IS DISTINCT FROM @storedId))", new { batchId, storedId }, cancellationToken: CancellationToken.None));
    }

    private async Task<StagedAttachment> StageBodyAsync(TransferGrant grant, HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength > limits.MaxBytes)
        {
            throw ApiException.Validation(limits.FileTooLargeMessage);
        }

        // The store counts the bytes and refuses the one past the limit, so Kestrel's own cap (30 MB by default) is lifted.
        if (request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } cap)
        {
            cap.MaxRequestBodySize = null;
        }

        await using var body = new BufferedReadStream(request.Body, BufferSize);
        await body.EnsureBufferedAsync(SniffBytes, cancellationToken);
        if (!LooksLikeHtml(body.BufferedData))
        {
            throw ApiException.Validation(NotHtmlMessage);
        }

        return await attachments.StageAsync(
            grant.WorkItemId, grant.Name, grant.ContentType, body, new AttachmentSource(grant.AgentStamp, Via), cancellationToken: cancellationToken, design: true);
    }

    // A batch whose session is gone is failed first, so the design only counts as working while its session is live.
    private async Task<Guid> RequireWorkingBatchAsync(TransferGrant grant, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await DesignBatchSettling.SettleAsync(connection, null, sessions, grant.WorkItemId, grant.Name, clock.GetUtcNow(), cancellationToken);
        return await WorkingBatchAsync(connection, grant, cancellationToken);
    }

    private static async Task<Guid> WorkingBatchAsync(NpgsqlConnection connection, TransferGrant grant, CancellationToken cancellationToken)
        => await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(WorkingSql, new { featureId = grant.WorkItemId, name = grant.Name }, cancellationToken: cancellationToken))
            ?? throw ApiException.Validation(NoBatchMessage);

    // The first non-blank byte after an optional byte order mark is "<" and the first kilobyte has no NUL: an HTML page, not a picture or a binary.
    private static bool LooksLikeHtml(ArraySegment<byte> head)
    {
        var bytes = head.AsSpan();
        if (bytes.Length > SniffBytes)
        {
            bytes = bytes[..SniffBytes];
        }

        if (bytes.IndexOf((byte)0) >= 0)
        {
            return false;
        }

        if (bytes.StartsWith("\uFEFF"u8))
        {
            bytes = bytes[3..];
        }

        var first = bytes.IndexOfAnyExcept(" \t\r\n"u8);
        return first >= 0 && bytes[first] == (byte)'<';
    }
}
