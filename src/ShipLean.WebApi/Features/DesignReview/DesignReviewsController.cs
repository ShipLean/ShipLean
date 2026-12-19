using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.DesignReview;
using ShipLean.Contracts.DesignReview;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.DesignReview;

[Route("api")]
public sealed class DesignReviewsController(IDesignReviewPage page) : ApiControllerBase
{
    [HttpGet("projects/{projectId:guid}/design/reviews/{itemKey}")]
    [ProducesResponseType<DesignReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<DesignReviewDto> Get(Guid projectId, string itemKey, [FromQuery] string? name, CancellationToken cancellationToken)
        => page.GetAsync(projectId, itemKey, name, cancellationToken);
}
