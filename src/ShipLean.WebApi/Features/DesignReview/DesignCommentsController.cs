using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.DesignReview;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.DesignReview;

[Route("api/work-items/{id:guid}/design/comments")]
public sealed class DesignCommentsController(DesignCommentCommands commands) : ApiControllerBase
{
    [HttpPost]
    [ProducesResponseType<DesignCommentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<DesignCommentDto> Add(Guid id, DesignCommentRequest body, CancellationToken cancellationToken)
        => commands.AddAsync(id, body, cancellationToken);

    [HttpPost("{commentId:guid}/replies")]
    [ProducesResponseType<DesignCommentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<DesignCommentDto> Reply(Guid id, Guid commentId, DesignReplyRequest body, CancellationToken cancellationToken)
        => commands.ReplyAsync(id, commentId, body, cancellationToken);

    [HttpPost("{commentId:guid}/resolve")]
    [ProducesResponseType<DesignCommentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<DesignCommentDto> Resolve(Guid id, Guid commentId, CancellationToken cancellationToken)
        => commands.ResolveAsync(id, commentId, cancellationToken);

    [HttpPost("{commentId:guid}/reopen")]
    [ProducesResponseType<DesignCommentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public Task<DesignCommentDto> Reopen(Guid id, Guid commentId, CancellationToken cancellationToken)
        => commands.ReopenAsync(id, commentId, cancellationToken);
}
