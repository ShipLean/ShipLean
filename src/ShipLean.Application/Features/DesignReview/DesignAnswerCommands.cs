using Agoda.IoC.Core;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview;

// POST api/work-items/{id}/design/answers. Access first, then the gate, then the answer.
[RegisterPerRequest]
public sealed class DesignAnswerCommands(IProjectAccess access, IDesignReviewGate gate)
{
    public async Task<DesignAnswerDto> ConfirmAsync(Guid workItemId, DesignAnswerRequest request, CancellationToken cancellationToken)
    {
        var (projectId, _) = await access.RequireAsync(ProjectItem.WorkItem, workItemId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);

        // TODO: store the answer, answer the decision or question it names, publish DesignReviewChanged and count design_review.answer_confirmed; the answers lane replaces this.
        return new DesignAnswerDto(Guid.NewGuid(), request.Question, request.Value, request.Label, DesignAnswerRecord.None, "Joel", "just now", false);
    }
}
