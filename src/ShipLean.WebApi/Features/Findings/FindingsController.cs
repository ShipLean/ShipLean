using Microsoft.AspNetCore.Mvc;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Findings;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Findings;

// The Findings page (K6): ?installation=<host or host:port>.
[Route("api/projects/{projectId:guid}/findings")]
public sealed class FindingsController(IFindingsView view) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<FindingsViewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<FindingsViewDto> Get(Guid projectId, [FromQuery] FindingsQuery query, CancellationToken cancellationToken)
        => view.GetAsync(projectId, query, cancellationToken);
}
