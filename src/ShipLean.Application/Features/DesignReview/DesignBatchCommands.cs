using Agoda.IoC.Core;
using ShipLean.Application.Features.DesignReview.Agent;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview;

// POST api/work-items/{id}/design/batches and .../design/session/end. Access first, then the gate, then the work.
[RegisterPerRequest]
public sealed class DesignBatchCommands(IProjectAccess access, IDesignReviewGate gate)
{
    public async Task<DesignBatchDto> SendAsync(Guid workItemId, DesignBatchRequest request, CancellationToken cancellationToken)
    {
        await RequireAsync(workItemId, cancellationToken);

        // TODO: insert the batch, hand it to the design's agent session, publish DesignReviewChanged and count design_review.batch_sent; the agent lane replaces this.
        return FakeDesignAgentReads.Batch with { Id = Guid.NewGuid(), Items = request.Items.Count };
    }

    public async Task EndAsync(Guid workItemId, DesignSessionEndRequest request, CancellationToken cancellationToken)
    {
        await RequireAsync(workItemId, cancellationToken);

        // TODO: end the design's agent session, fail its open batch, publish DesignReviewChanged and count design_review.session_ended; the agent lane replaces this.
    }

    private async Task RequireAsync(Guid workItemId, CancellationToken cancellationToken)
    {
        var (projectId, _) = await access.RequireAsync(ProjectItem.WorkItem, workItemId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
    }
}
