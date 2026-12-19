using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.DesignReview;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.DesignReview;

[Route("api/work-items/{id:guid}/design")]
public sealed class DesignBatchesController(DesignBatchCommands commands) : ApiControllerBase
{
    [HttpPost("batches")]
    [ProducesResponseType<DesignBatchDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status409Conflict)]
    public Task<DesignBatchDto> Send(Guid id, DesignBatchRequest body, CancellationToken cancellationToken)
        => commands.SendAsync(id, body, cancellationToken);

    [HttpPost("session/end")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<NoContentResult> End(Guid id, DesignSessionEndRequest body, CancellationToken cancellationToken)
        => NoContentAfter(commands.EndAsync(id, body, cancellationToken));
}
