using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Http;
using Npgsql;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.DesignReview.Frames;

// What GET /api/design-frames/{token}/{name} does: the live attachment of that exact name on the token's Feature, as the token's user (project access is
// checked again). Like a mock-up's files, a design's sibling files need no mark. A token that is not live, an archived file, a file that is not on the
// item and an agent session's run log to a non-admin all answer the same 404. The caller disposes the content.
public sealed class DesignFrameFiles(ITransferTokens tokens, IProjectAccess access, IAttachmentStore store, IRunLogAttachments runLogs, IDesignReviewGate gate, NpgsqlDataSource dataSource)
{
    private const string NotValid = "That design link is not valid.";

    private const string SelectLiveByName = "SELECT id FROM attachment WHERE work_item_id = @workItemId AND name = @name AND archived_at IS NULL ORDER BY created_at DESC LIMIT 1";

    public async Task<(AttachmentDto Attachment, BlobContent Content)> OpenAsync(string token, string name, HttpRequest request, CancellationToken cancellationToken)
    {
        var grant = await tokens.FindAsync(TransferKind.DesignFrame, token, cancellationToken) ?? throw ApiException.NotFound(NotValid);
        // The request acts as the token's user from here on (ICurrentUser reads the principal).
        request.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, grant.UserId.ToString())], "design-frame-token"));
        var (projectId, role) = await access.RequireAsync(ProjectItem.WorkItem, grant.WorkItemId, ProjectRole.Member, cancellationToken);
        // The gate is checked on every request (C8): a token minted before design review was turned off stops working at once.
        await gate.RequireEnabledAsync(projectId, cancellationToken);
        Guid attachmentId;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            attachmentId = await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
                SelectLiveByName, new { workItemId = grant.WorkItemId, name }, cancellationToken: cancellationToken)) ?? throw ApiException.NotFound(NotValid);
        }

        if (await runLogs.IsHiddenAsync(attachmentId, role, cancellationToken))
        {
            throw ApiException.NotFound(NotValid);
        }

        var (attachment, content) = await store.OpenAsync(attachmentId, cancellationToken);
        return (attachment, content);
    }
}
