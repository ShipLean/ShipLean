using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.WorkItemDetails.Attachments;

[Route("api/attachments/{id:guid}")]
public sealed class AttachmentVideoController(VideoView view) : ApiControllerBase
{
    [HttpGet("video")]
    [ProducesResponseType<AttachmentVideoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<AttachmentVideoDto> View(Guid id, CancellationToken cancellationToken)
        => view.ViewAsync(id, cancellationToken);

    // Counts one play: the client calls it once per page load, on the first play.
    [HttpPost("plays")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<NoContentResult> Play(Guid id, CancellationToken cancellationToken)
        => NoContentAfter(view.CheckPlayableAsync(id, cancellationToken));
}
