using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.Agents;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;

namespace ShipLean.Application.Features.DesignReview;

// POST api/attachments/{id}/design: access first, then the run-log check, then the gate, then the store's own rules (an HTML page on a Feature, else not_a_design).
[RegisterPerRequest]
public sealed class DesignMarks(IProjectAccess access, IDesignReviewGate gate, IAttachmentStore store, IRunLogAttachments runLogs, IUsageScope usage)
{
    public async Task<AttachmentDto> SetAsync(Guid attachmentId, DesignMarkRequest request, CancellationToken cancellationToken)
    {
        var (projectId, role) = await access.RequireAsync(ProjectItem.Attachment, attachmentId, ProjectRole.Member, cancellationToken);
        // A hidden run log is a 404 whether review is on or off, so the gate must not answer first.
        if (await runLogs.IsHiddenAsync(attachmentId, role, cancellationToken))
        {
            throw ApiException.NotFound("That attachment does not exist.");
        }

        await gate.RequireEnabledAsync(projectId, cancellationToken);

        var marked = await store.SetDesignAsync(attachmentId, request.Design, cancellationToken);
        usage.AddProperty(UsageProps.Enabled, request.Design);
        return marked;
    }
}
