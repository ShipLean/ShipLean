using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.DesignReview;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.DesignReview;

[Route("api/work-items/{id:guid}/design/answers")]
public sealed class DesignAnswersController(DesignAnswerCommands commands) : ApiControllerBase
{
    [HttpPost]
    [ProducesResponseType<DesignAnswerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<DesignAnswerDto> Confirm(Guid id, DesignAnswerRequest body, CancellationToken cancellationToken)
        => commands.ConfirmAsync(id, body, cancellationToken);
}
