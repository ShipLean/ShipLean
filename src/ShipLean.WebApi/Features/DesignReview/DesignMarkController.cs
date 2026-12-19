using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.DesignReview;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.DesignReview;

[Route("api/attachments/{id:guid}/design")]
public sealed class DesignMarkController(DesignMarks marks) : ApiControllerBase
{
    [HttpPost]
    [ProducesResponseType<AttachmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<AttachmentDto> Set(Guid id, DesignMarkRequest body, CancellationToken cancellationToken)
        => marks.SetAsync(id, body, cancellationToken);
}
