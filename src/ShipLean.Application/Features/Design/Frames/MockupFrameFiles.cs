using System.Security.Claims;
using Agoda.IoC.Core;
using Dapper;
using Microsoft.AspNetCore.Http;
using Npgsql;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Design.Frames;

// What GET /api/mockups/{token}/{name} does: the live attachment of that exact name on the token's Feature, as the token's user (project
// access is checked again). The file needs no mark (a page links its sibling files by name). A token that is not live, an archived file,
// a file that is not on the Feature and an agent session's run log to a non-admin all answer the same 404. The caller disposes the content.
[RegisterPerRequest]
public sealed class MockupFrameFiles(ITransferTokens tokens, IProjectAccess access, AttachmentStore store, IRunLogAttachments runLogs, NpgsqlDataSource dataSource)
{
    private const string NotValid = "That mock-up link is not valid.";

    private const string SelectLiveByName = "SELECT id FROM attachment WHERE work_item_id = @workItemId AND name = @name AND archived_at IS NULL ORDER BY created_at DESC LIMIT 1";

    public async Task<(AttachmentDto Attachment, BlobContent Content)> OpenAsync(string token, string name, HttpRequest request, CancellationToken cancellationToken)
    {
        var grant = await tokens.FindAsync(TransferKind.MockupFrame, token, cancellationToken) ?? throw ApiException.NotFound(NotValid);
        // The request acts as the token's user from here on (ICurrentUser reads the principal).
        request.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, grant.UserId.ToString())], "mockup-token"));
        var (_, role) = await access.RequireAsync(ProjectItem.WorkItem, grant.WorkItemId, ProjectRole.Member, cancellationToken);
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

        var (attachment, content, _) = await store.OpenServedAsync(attachmentId, cancellationToken);
        return (attachment, content);
    }
}
