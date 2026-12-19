using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.WorkItemDetails.Attachments;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.WorkItemDetails.Attachments;

[Route("api/attachments/{id:guid}")]
public sealed class AttachmentFrameController(HtmlPageView view) : ApiControllerBase
{
    // A POST: each open mints a new frame token.
    [HttpPost("frame")]
    [ProducesResponseType<AttachmentFrameDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<AttachmentFrameDto> Open(Guid id, CancellationToken cancellationToken)
        => view.OpenAsync(id, cancellationToken);
}
