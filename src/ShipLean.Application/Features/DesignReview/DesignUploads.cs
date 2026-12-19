using System.Security.Claims;
using Agoda.IoC.Core;
using Microsoft.AspNetCore.Http;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.DesignReview;

// PUT api/uploads/design?token=: an agent's `curl -T` of the next version. Anonymous: the designUpload token is the credential, and any token that is not live
// answers the same 404. The request acts as the token's user from here on, then the access check and the gate run as for any other route.
[RegisterPerRequest]
public sealed class DesignUploads(ITransferTokens tokens, IProjectAccess access, IDesignReviewGate gate, IAttachmentStore attachments)
{
    public async Task<AttachmentDto> UploadAsync(string token, HttpRequest request, CancellationToken cancellationToken)
    {
        var grant = await tokens.FindAsync(TransferKind.DesignUpload, token, cancellationToken)
            ?? throw ApiException.NotFound("That upload link is not valid.");
        request.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, grant.UserId.ToString())], "upload-token"));
        var (projectId, _) = await access.RequireAsync(ProjectItem.WorkItem, grant.WorkItemId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);

        // TODO: claim the token, refuse unless the design has a working batch and the body is HTML within the size limit, store the body as the next version attributed to the
        // agent, mark the batch returned and count design_review.version_returned; the agent lane replaces this. Until then the design's current version is answered and nothing is stored.
        return (await attachments.ListAsync(grant.WorkItemId, cancellationToken)).FirstOrDefault(a => a.Name == grant.Name && a.Design)
            ?? throw ApiException.NotFound("That upload link is not valid.");
    }
}
