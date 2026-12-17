using Microsoft.AspNetCore.Mvc;
using ShipLean.Application.Features.Design;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.WebApi.Infrastructure;

namespace ShipLean.WebApi.Features.Design;

[Route("api")]
public sealed class DesignMockupsController(DesignEndpoints endpoints) : ApiControllerBase
{
    [HttpGet("projects/{projectId:guid}/design/mockups")]
    [ProducesResponseType<DesignMockupsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<DesignMockupsDto> List(Guid projectId, CancellationToken cancellationToken)
        => endpoints.ListAsync(projectId, cancellationToken);

    [HttpGet("projects/{projectId:guid}/design/mockups/{itemKey}")]
    [ProducesResponseType<FeatureMockupsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    public Task<FeatureMockupsDto> Feature(Guid projectId, string itemKey, CancellationToken cancellationToken)
        => endpoints.FeatureAsync(projectId, itemKey, cancellationToken);
}
