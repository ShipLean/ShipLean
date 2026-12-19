using Agoda.IoC.Core;
using ShipLean.Application.Features.DesignReview.Comments;
using ShipLean.Contracts;
using ShipLean.Contracts.DesignReview;

namespace ShipLean.Application.Features.DesignReview;

// The comment routes under api/work-items/{id}/design/comments. Each is access first, then the gate, then the work.
[RegisterPerRequest]
public sealed class DesignCommentCommands(IProjectAccess access, IDesignReviewGate gate)
{
    public async Task<DesignCommentDto> AddAsync(Guid workItemId, DesignCommentRequest request, CancellationToken cancellationToken)
    {
        await RequireAsync(workItemId, cancellationToken);

        // TODO: store the comment, publish DesignReviewChanged and count design_review.comment_added; the comments lane replaces this.
        return FakeDesignCommentReads.Open with { Id = Guid.NewGuid(), AttachmentId = request.AttachmentId, Anchor = request.Anchor, Body = request.Body, Replies = [] };
    }

    public async Task<DesignCommentDto> ReplyAsync(Guid workItemId, Guid commentId, DesignReplyRequest request, CancellationToken cancellationToken)
    {
        await RequireAsync(workItemId, cancellationToken);

        // TODO: store the reply and publish DesignReviewChanged; the comments lane replaces this.
        return FakeDesignCommentReads.Open with { Id = commentId, Replies = [new DesignReplyDto(Guid.NewGuid(), request.Body, "Joel", false, "just now", false)] };
    }

    public async Task<DesignCommentDto> ResolveAsync(Guid workItemId, Guid commentId, CancellationToken cancellationToken)
    {
        await RequireAsync(workItemId, cancellationToken);

        // TODO: resolve the comment as the caller and publish DesignReviewChanged; the comments lane replaces this.
        return FakeDesignCommentReads.Open with { Id = commentId, Resolved = new DesignResolvedDto("Joel", false, 1, "just now") };
    }

    public async Task<DesignCommentDto> ReopenAsync(Guid workItemId, Guid commentId, CancellationToken cancellationToken)
    {
        await RequireAsync(workItemId, cancellationToken);

        // TODO: reopen the comment, publish DesignReviewChanged and count design_review.comment_reopened; the comments lane replaces this.
        return FakeDesignCommentReads.Open with { Id = commentId, Resolved = null };
    }

    private async Task RequireAsync(Guid workItemId, CancellationToken cancellationToken)
    {
        var (projectId, _) = await access.RequireAsync(ProjectItem.WorkItem, workItemId, ProjectRole.Member, cancellationToken);
        await gate.RequireEnabledAsync(projectId, cancellationToken);
    }
}
